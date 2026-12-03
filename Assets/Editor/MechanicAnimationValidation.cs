using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MechanicAnimationValidation
{
    private const string SessionKey = "Contar.MechanicAnimationValidation";
    private static readonly string[] ProgressKeys =
    {
        "contar.progress.highestClearedStageIndex", "contar.progress.updatedAtUtcTicks"
    };
    private static IEnumerator validation;
    private static double deadline;
    private static GameManager game;
    private static GameFlowController flow;
    private static MapGenerator map;
    private static string captureDirectory;
    private static bool capturedWomhole;
    private static bool capturedDelivery;
    private static bool capturedUnlock;

    static MechanicAnimationValidation()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Tools/Contar/Validate Mechanic Animations")]
    public static void Run()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.name != "InGameScene" || scene.isDirty)
            throw new InvalidOperationException("Open a saved InGameScene outside Play Mode before validation.");

        SessionState.SetBool(SessionKey, true);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode && validation != null)
            Finish();

        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SessionKey, false))
            return;

        validation = Verify();
        deadline = EditorApplication.timeSinceStartup + 240;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Mechanic animation validation timed out.");

            if (validation.MoveNext())
                return;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
        }

        Finish();
        EditorApplication.ExitPlaymode();
    }

    private static void Finish()
    {
        (validation as IDisposable)?.Dispose();
        validation = null;
        EditorApplication.update -= Tick;
        SessionState.EraseBool(SessionKey);
    }

    private static IEnumerator Verify()
    {
        while (Time.frameCount < 5)
            yield return null;

        game = GameManager.Instance;
        map = game.MapGenerator;
        flow = UnityEngine.Object.FindFirstObjectByType<GameFlowController>();
        while (Read<bool>(flow, "isMapRevealPlaying") || Read<bool>(game, "isInputBlocked"))
        {
            Call(flow, "EndTutorial", false);
            Call(flow, "EndSwipeTutorial", false, false);
            yield return null;
        }

        StageProgressService progress = game.ProgressService;
        StageProgressSnapshot originalProgress = progress.CreateSnapshot();
        object progressListeners = Read<object>(progress, "PersistentProgressChanged");
        bool[] hadKeys = { PlayerPrefs.HasKey(ProgressKeys[0]), PlayerPrefs.HasKey(ProgressKeys[1]) };
        int originalHighest = PlayerPrefs.GetInt(ProgressKeys[0]);
        string originalTicks = PlayerPrefs.GetString(ProgressKeys[1]);
        Write(progress, "PersistentProgressChanged", null);
        captureDirectory = Path.Combine(Path.GetTempPath(), "ContarMechanicAnimations");
        Directory.CreateDirectory(captureDirectory);
        capturedWomhole = false;
        capturedDelivery = false;
        capturedUnlock = false;
        try
        {
            for (int number = 29; number <= 40; number++)
            {
                IEnumerator replay = Replay(number, null);
                while (replay.MoveNext())
                    yield return replay.Current;
            }

            foreach (string interruption in new string[] { "departure", "arrival", "delivery", "unlock" })
            {
                int number = interruption == "departure" || interruption == "arrival" ? 35 : 32;
                IEnumerator replay = Replay(number, interruption);
                while (replay.MoveNext())
                    yield return replay.Current;
            }

            Require(capturedWomhole && capturedDelivery && capturedUnlock, "Every animation must be observed across actual frames.");
            Debug.Log($"[MechanicAnimationValidation] PASS: stages 029-040 solver routes and remaining moves; zero-cost paired travel, key delivery, input guards, and four mid-animation restarts. Captures: {captureDirectory}");
        }
        finally
        {
            if (hadKeys[0])
                PlayerPrefs.SetInt(ProgressKeys[0], originalHighest);
            else
                PlayerPrefs.DeleteKey(ProgressKeys[0]);

            if (hadKeys[1])
                PlayerPrefs.SetString(ProgressKeys[1], originalTicks);
            else
                PlayerPrefs.DeleteKey(ProgressKeys[1]);

            PlayerPrefs.Save();
            typeof(StageProgressService).GetProperty(nameof(StageProgressService.HighestClearedStageIndex))
                .SetValue(progress, originalProgress.highestClearedStageIndex);
            typeof(StageProgressService).GetProperty(nameof(StageProgressService.UpdatedAtUtcTicks))
                .SetValue(progress, originalProgress.updatedAtUtcTicks);
            Write(progress, "PersistentProgressChanged", progressListeners);
        }
    }

    private static IEnumerator Replay(int number, string interruption)
    {
        MapData stage = AssetDatabase.LoadAssetAtPath<MapData>($"Assets/Data/Stages/Stage_{number:000}.asset");
        PuzzleSolveResult solution = PuzzleSolver.SolveInitial(stage);
        Require(solution.IsSolvable, $"Stage {number} must be solvable.");
        Call(flow, "EndTutorial", false);
        Call(flow, "EndSwipeTutorial", false, false);
        game.SetStage(stage, number - 1);
        game.SetInputBlocked(false);
        yield return null;

        PlayerController player = Read<PlayerController>(game, "player");
        Transform playerVisual = Read<Transform>(player, "visualRoot");
        Vector3 playerScale = playerVisual.localScale;
        KeyFollower key = Read<KeyFollower>(map, "keyFollower");
        Transform keyVisual = key == null ? null : key.transform.Find("Visual");
        Vector3 keyScale = keyVisual == null ? Vector3.one : keyVisual.localScale;
        PuzzleMechanicLayout layout = Read<PuzzleMechanicLayout>(map, "mechanicLayout");
        bool checkKeyArtwork = number == 32 && interruption == null;
        SpriteRenderer exitRenderer = null;
        Bounds lockedBounds = default;
        bool observedFollow = false;
        if (checkKeyArtwork)
        {
            Require(map.TryGetExitTile(out ExitTile lockedExit), "The tutorial exit must exist.");
            exitRenderer = lockedExit.GetComponent<SpriteRenderer>();
            lockedBounds = exitRenderer.bounds;
            Require(AssetDatabase.GetAssetPath(exitRenderer.sprite) == "Assets/Art/Board/LockedExitTile.png",
                "The key tutorial must start with the locked exit artwork.");
            SpriteRenderer keyRenderer = keyVisual.GetComponent<SpriteRenderer>();
            Require(keyRenderer != null && keyRenderer.enabled && AssetDatabase.GetAssetPath(keyRenderer.sprite) == "Assets/Art/Board/Key.png",
                "The follower must display the gold key sprite.");
            SpriteRenderer halo = keyVisual.Find("Halo")?.GetComponent<SpriteRenderer>();
            SpriteRenderer star = playerVisual.GetComponent<SpriteRenderer>();
            Require(halo != null && halo.enabled && halo.sprite != null && star != null
                && halo.sortingLayerID == keyRenderer.sortingLayerID && keyRenderer.sortingLayerID == star.sortingLayerID
                && halo.sortingOrder < keyRenderer.sortingOrder && keyRenderer.sortingOrder < star.sortingOrder,
                "The star must draw over the key, with its halo behind both.");
            Require(DG.Tweening.DOTween.IsTweening(halo.transform), "The key halo must pulse while visible.");
            Capture("key-and-locked-exit");
        }
        foreach (PuzzleRouteStep step in solution.Route)
        {
            Vector2Int entry = player.GridPosition + step.Direction;
            Vector2Int destination = layout.ResolveWomhole(entry);
            bool travels = !step.PushesObstacle && destination != entry;
            bool carrying = Read<PuzzleKeyState>(map, "keyState").Phase == PuzzleKeyPhase.Following;
            int movesBefore = game.CurrentMoveCount;
            game.OnSwipe(step.Direction);
            int busyFrames = 0;
            bool observedArrival = false;
            while (IsBusy(player))
            {
                busyFrames++;
                if (travels)
                {
                    Require(game.CurrentMoveCount == movesBefore, "Wormhole travel must cost zero moves.");
                    if (player.GridPosition == destination)
                    {
                        observedArrival = true;
                        if (carrying)
                        {
                            Require(Read<PuzzleKeyState>(map, "keyState").Position == destination,
                                "Carried key and player must teleport in the same frame.");
                            Require(Vector3.Distance(key.transform.position, player.transform.position) < 0.001f,
                                "Carried key must arrive at the player's position.");
                        }
                    }
                }

                bool delivering = Read<bool>(game, "isDeliveringKey");
                if ((travels && player.GridPosition == entry) || delivering)
                {
                    int blockedMoves = game.CurrentMoveCount;
                    game.OnSwipe(step.Direction);
                    Require(game.CurrentMoveCount == blockedMoves, "Input must be ignored while a mechanic is playing.");
                    Require(!game.TrySolveCurrentState(out PuzzleSolveResult busySolution),
                        "Hints must wait for the animation to settle.");
                }

                ExitTile exit;
                map.TryGetExitTile(out exit);
                bool absorbing = delivering && key != null && key.gameObject.activeSelf
                    && Read<object>(key, "visualTween") != null;
                bool unlocking = exit != null && Read<object>(exit, "unlockSequence") != null;
                if (!capturedWomhole && travels && observedArrival && playerVisual.localScale.magnitude < playerScale.magnitude * 0.8f)
                {
                    Capture("womhole-arrival");
                    capturedWomhole = true;
                }
                if (!capturedDelivery && absorbing && keyVisual.localScale.magnitude < keyScale.magnitude * 0.8f)
                {
                    Capture("key-absorption");
                    capturedDelivery = true;
                }
                if (!capturedUnlock && unlocking && exit.transform.localScale.x < 0.8f)
                {
                    Capture("exit-unlocking");
                    capturedUnlock = true;
                }

                bool interruptNow = interruption == "departure" && travels && carrying && player.GridPosition == entry
                        && playerVisual.localScale.magnitude < playerScale.magnitude * 0.8f
                    || interruption == "arrival" && travels && carrying && observedArrival
                    || interruption == "delivery" && absorbing
                    || interruption == "unlock" && unlocking;
                if (interruptNow)
                {
                    Call(flow, "OnRestartRequested");
                    while (Read<bool>(flow, "isMapRevealPlaying"))
                        yield return null;

                    Call(flow, "EndTutorial", false);
                    Call(flow, "EndSwipeTutorial", false, false);
                    game.SetInputBlocked(false);
                    yield return null;
                    Require(player == null && (key == null || !key.gameObject.activeInHierarchy), "Restart must destroy old animated objects.");
                    PlayerController restartedPlayer = Read<PlayerController>(game, "player");
                    Require(!IsBusy(restartedPlayer) && game.State == GameState.Playing, "Restart must release input guards.");
                    Require(game.CurrentMoveCount == stage.startMoveCount, "Restart must restore the move budget.");
                    Require(Read<PuzzleKeyState>(map, "keyState").Phase == PuzzleKeyPhase.Waiting, "Restart must respawn the key.");
                    Require(map.TryGetExitTile(out ExitTile restartedExit) && restartedExit.condition == ExitCondition.KeyRequired,
                        "Restart must restore the locked exit.");
                    Require(game.TrySolveCurrentState(out PuzzleSolveResult restartedSolution) && restartedSolution.IsSolvable,
                        "Hints must work after an interrupted animation.");
                    Debug.Log($"[MechanicAnimationValidation] Restart during {interruption}: PASS");
                    yield break;
                }

                yield return null;
            }

            Require(busyFrames > 0, "Movement must animate over actual frames.");
            Require(Vector3.Distance(playerVisual.localScale, playerScale) < 0.001f, "Player scale must return to its baseline.");
            if (travels)
                Require(observedArrival && player.GridPosition == destination, "Wormhole animation must reach its partner.");

            if (game.State == GameState.Playing)
            {
                PuzzleKeyState settledKey = Read<PuzzleKeyState>(map, "keyState");
                if (checkKeyArtwork && !carrying && settledKey.Phase == PuzzleKeyPhase.Following)
                {
                    Require(player.GridPosition == settledKey.Position, "Pickup must show the star over the key.");
                    Capture("key-pickup-overlap");
                    yield return null;
                }
                if (checkKeyArtwork && settledKey.Phase == PuzzleKeyPhase.Following && settledKey.Position != layout.KeySpawn)
                {
                    while (DG.Tweening.DOTween.IsTweening(key.transform))
                        yield return null;
                    Vector3 target = map.GridToWorld(settledKey.Position.x, settledKey.Position.y);
                    Require(Vector2.Distance(keyVisual.position, target) < 0.001f, "The visible key must follow to its next cell.");
                    if (!observedFollow)
                        Capture("key-follow");
                    observedFollow = true;
                }
                Require(game.TrySolveCurrentState(out PuzzleSolveResult currentSolution) && currentSolution.IsSolvable,
                    "The hint solver must agree with the settled runtime state.");
                if (Read<PuzzleKeyState>(map, "keyState").Phase == PuzzleKeyPhase.Delivered)
                {
                    Require(map.TryGetExitTile(out ExitTile openExit) && openExit.condition == ExitCondition.Free,
                        "Delivery must open the exit before input resumes.");
                    Require(!key.gameObject.activeSelf, "The delivered key must be consumed.");
                    if (checkKeyArtwork)
                    {
                        Require(observedFollow, "The tutorial must show the key following before delivery.");
                        Require(AssetDatabase.GetAssetPath(exitRenderer.sprite) == "Assets/Art/Board/AnyExitTile.png",
                            "The delivered key must reveal the free exit sprite.");
                        Require(Vector2.Distance(lockedBounds.center, exitRenderer.bounds.center) < 0.006f
                            && Vector2.Distance(lockedBounds.size, exitRenderer.bounds.size) < 0.012f,
                            $"Exit artwork must keep its center and size: {lockedBounds} -> {exitRenderer.bounds}.");
                        Capture("key-exit-open");
                        Debug.Log($"[MechanicAnimationValidation] Key artwork: followed, absorbed, open. Bounds {lockedBounds} -> {exitRenderer.bounds}");
                    }
                }
            }
        }

        Require(interruption == null, $"The {interruption} restart checkpoint must be reached.");
        Require(game.State == GameState.Cleared && game.CurrentMoveCount == solution.RemainingMoves,
            $"Stage {number}: runtime clear and remaining moves must match the solver.");
        Debug.Log($"[MechanicAnimationValidation] Stage {number:000}: clear, remaining={game.CurrentMoveCount}, solver={solution.RemainingMoves}");
    }

    private static bool IsBusy(PlayerController player)
    {
        return player.IsMoving || Read<bool>(game, "isDeliveringKey") || Read<bool>(game, "isInputBlocked");
    }

    private static void Capture(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(captureDirectory, name + ".png"));
    }

    private static T Read<T>(object target, string field)
    {
        return (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }

    private static void Write(object target, string field, object value)
    {
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    private static void Call(object target, string method, params object[] arguments)
    {
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
