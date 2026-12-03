using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class ExitConditionIntroValidation
{
    private const string SessionKey = "Contar.ExitConditionIntroValidation";
    private static IEnumerator validation;
    private static double deadline;
    private static GameFlowController flow;
    private static GameUIView view;
    private static GameUIPresenter presenter;
    private static GameManager game;
    private static ExitConditionIntroController intro;
    private static TMP_Text hud;

    static ExitConditionIntroValidation()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.delayCall += () =>
        {
            string request = System.IO.Path.Combine(Application.dataPath, "../.utmp/check-fast-restarts.pending");
            if (!System.IO.File.Exists(request)) return;
            Debug.Log($"[RestartInput] Requested in {SceneManager.GetActiveScene().name}, play={EditorApplication.isPlayingOrWillChangePlaymode}, dirty={SceneManager.GetActiveScene().isDirty}");
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            System.IO.File.Delete(request);
            Run();
        };
    }

    [MenuItem("Tools/Contar/Validate Exit Condition Intro")]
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
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SessionKey, false))
            return;

        validation = Verify();
        deadline = EditorApplication.timeSinceStartup + 90;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Exit condition intro validation timed out.");

            if (validation.MoveNext())
                return;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
        }

        (validation as IDisposable)?.Dispose();
        EditorApplication.update -= Tick;
        SessionState.EraseBool(SessionKey);
        EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Verify()
    {
        while (Time.frameCount < 5 || !LocalizationSettings.InitializationOperation.IsDone)
            yield return null;

        flow = UnityEngine.Object.FindFirstObjectByType<GameFlowController>();
        view = UnityEngine.Object.FindFirstObjectByType<GameUIView>();
        presenter = UnityEngine.Object.FindFirstObjectByType<GameUIPresenter>();
        game = GameManager.Instance;
        intro = view.GetComponent<ExitConditionIntroController>();
        hud = Read<TMP_Text>(view, "exitConditionText");
        while (Read<bool>(flow, "isMapRevealPlaying") || IsPresenting())
            yield return null;

        Call(flow, "EndTutorial", false);
        Call(flow, "EndSwipeTutorial", false, false);
        HashSet<int> shown = (HashSet<int>)typeof(GameFlowController).GetField(
            "shownExitConditionIntroStages", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        HashSet<int> originalShown = new HashSet<int>(shown);
        UnityEngine.Localization.Locale originalLocale = LocalizationSettings.SelectedLocale;
        try
        {
            foreach (int stageNumber in new int[] { 2, 41 })
            {
                IEnumerator gestures = CheckRestartInput(stageNumber, stageNumber == 2 ? Vector2Int.right : Vector2Int.up);
                while (gestures.MoveNext())
                    yield return gestures.Current;
            }
            foreach (string localeCode in new string[] { "ko", "en" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(localeCode);
                foreach (ExitCondition condition in new ExitCondition[] { ExitCondition.OddOnly, ExitCondition.EvenOnly })
                {
                    MapData stage = FindStage(condition, out int stageIndex);
                    shown.Remove(stageIndex);
                    game.SetStage(stage, stageIndex);
                    Call(flow, "PlayMapReveal", true, false);
                    Require(!IsHudVisible(), "HUD must be hidden from the beginning of the map reveal.");
                    IEnumerator first = CheckFirstIntro();
                    while (first.MoveNext())
                        yield return first.Current;

                    Call(flow, "OnRestartRequested");
                    IEnumerator retry = CheckRetry();
                    while (retry.MoveNext())
                        yield return retry.Current;

                    Call(game, "Fail");
                    Call(flow, "OnRestartRequested");
                    IEnumerator failedRetry = CheckRetry();
                    while (failedRetry.MoveNext())
                        yield return failedRetry.Current;

                    string key = condition == ExitCondition.OddOnly ? "Text.ExitCondition_Odd" : "Text.ExitCondition_Even";
                    string expected = LocalizationSettings.StringDatabase.GetLocalizedString("UI", key);
                    Require(hud.text == expected, "The HUD must show the current localized condition.");
                    Debug.Log($"[ExitConditionIntroValidation] {localeCode} {condition}: hidden during reveal and intro, visible after completion and both retries.");
                }
            }

            foreach (ExitCondition condition in new ExitCondition[] { ExitCondition.Free, ExitCondition.KeyRequired })
            {
                MapData stage = FindStage(condition, out int stageIndex);
                game.SetStage(stage, stageIndex);
                Call(flow, "PlayMapReveal", true, false);
                while (Read<bool>(flow, "isMapRevealPlaying"))
                    yield return null;

                Require(!IsHudVisible() && !IsPresenting(), "Non-parity exits must not show a parity HUD or intro.");
                Call(flow, "EndTutorial", false);
                Call(flow, "EndSwipeTutorial", false, false);
            }

            Debug.Log("[ExitConditionIntroValidation] PASS: ko/en, odd/even, map reveal, complete effects, manual and failed retries, and non-parity exits.");
        }
        finally
        {
            LocalizationSettings.SelectedLocale = originalLocale;
            shown.Clear();
            shown.UnionWith(originalShown);
        }
    }

    private static IEnumerator CheckFirstIntro()
    {
        int frames = 0;
        bool observedIntro = false;
        while (Read<bool>(flow, "isMapRevealPlaying") || IsPresenting())
        {
            observedIntro |= IsPresenting();
            presenter.RefreshProgressView();
            Require(!IsHudVisible(), "HUD must stay hidden while the map or intro is presenting, including HUD refreshes.");
            frames++;
            yield return null;
        }

        Require(observedIntro && frames > 2, "The actual intro must advance over multiple frames.");
        Require(IsHudVisible(), "HUD must be visible after the intro completes.");
        Require(Read<GameObject>(intro, "impactEffectInstance") == null, "HUD must appear after the exit impact completes.");
    }

    private static IEnumerator CheckRestartInput(int number, Vector2Int firstDirection)
    {
        MapData stage = AssetDatabase.LoadAssetAtPath<MapData>($"Assets/Data/Stages/Stage_{number:000}.asset");
        game.SetStage(stage, number - 1);
        Call(flow, "PlayMapReveal", true, false);
        Require(Mathf.Approximately(Read<Sequence>(game.MapGenerator, "initialRevealSequence").Duration(), 0.8f),
            "Stage entry must keep the full reveal.");
        while (Read<bool>(game, "isInputBlocked"))
            yield return null;

        foreach (string buttonField in new string[] { "gameplayRetryButton", "primaryActionButton" })
        {
            bool afterFailure = buttonField == "primaryActionButton";
            Require(game.State == (afterFailure ? GameState.Failed : GameState.Playing), "Wrong restart source.");
            Button button = Read<Button>(view, buttonField);
            while (!button.gameObject.activeInHierarchy || !button.IsInteractable())
                yield return null;
            double clicked = Time.realtimeSinceStartupAsDouble;
            button.onClick.Invoke();
            PlayerController player = Read<PlayerController>(game, "player");
            Vector2Int start = player.GridPosition;
            Require(game.CurrentMoveCount == stage.startMoveCount && Read<bool>(game, "isInputBlocked"), "Restart must reset and guard input.");
            Require(Mathf.Approximately(Read<Sequence>(game.MapGenerator, "initialRevealSequence").Duration(), 0.2f),
                "Both restart buttons must use the short reveal.");
            while (Read<bool>(game, "isInputBlocked"))
                yield return null;

            double readyAfter = Time.realtimeSinceStartupAsDouble - clicked;
            SendSwipe(firstDirection);
            Require(player.IsMoving && game.CurrentMoveCount == stage.startMoveCount - 1, "The first pointer swipe must start exactly one move.");
            while (player.IsMoving)
                yield return null;
            Require(player.GridPosition == start + firstDirection, "The first pointer swipe must land on the expected tile.");
            Debug.Log($"[RestartInput] Stage {number:000}, {buttonField}: click-to-input {readyAfter:F3}s, first swipe {start} -> {player.GridPosition} PASS");
            if (!afterFailure)
            {
                while (game.State == GameState.Playing)
                {
                    game.OnSwipe(player.GridPosition == start ? firstDirection : -firstDirection);
                    Require(player.IsMoving, "The failure test route must move on each swipe.");
                    while (player.IsMoving)
                        yield return null;
                }
            }
        }
    }

    private static void SendSwipe(Vector2Int direction)
    {
        Mouse pointer = InputSystem.AddDevice<Mouse>();
        try
        {
            Vector2 start = new Vector2(Screen.width, Screen.height) * 0.5f;
            MouseState state = new MouseState { position = start };
            InputSystem.QueueStateEvent(pointer, state);
            InputSystem.Update();
            state = state.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(pointer, state);
            InputSystem.Update();
            state.position += (Vector2)direction * 100f;
            InputSystem.QueueStateEvent(pointer, state);
            InputSystem.Update();
            InputSystem.QueueStateEvent(pointer, state.WithButton(MouseButton.Left, false));
            InputSystem.Update();
        }
        finally
        {
            InputSystem.RemoveDevice(pointer);
        }
    }

    private static IEnumerator CheckRetry()
    {
        Require(IsHudVisible(), "A retry which skips the intro must display its HUD immediately.");
        while (Read<bool>(flow, "isMapRevealPlaying"))
        {
            presenter.RefreshProgressView();
            Require(IsHudVisible() && !IsPresenting(), "Retry must keep the HUD visible without replaying the completed intro.");
            yield return null;
        }

        Require(IsHudVisible(), "HUD must remain visible after retry.");
    }

    private static bool IsHudVisible()
    {
        return hud.gameObject.activeInHierarchy && hud.enabled && hud.color.a > 0.01f;
    }

    private static bool IsPresenting()
    {
        return Read<bool>(intro, "isAwaitingLocalizedText") || Read<object>(intro, "introSequence") != null;
    }

    private static MapData FindStage(ExitCondition condition, out int stageIndex)
    {
        for (int number = 7; number <= 40; number++)
        {
            if (number == 29 || number == 32)
                continue;

            MapData stage = AssetDatabase.LoadAssetAtPath<MapData>($"Assets/Data/Stages/Stage_{number:000}.asset");
            for (int y = 0; y < stage.height; y++)
            {
                for (int x = 0; x < stage.width; x++)
                {
                    SerializedTile tile = stage.rows[y].values[x];
                    if (tile.type != TileType.Exit || tile.exitCondition != condition)
                        continue;

                    stageIndex = number - 1;
                    return stage;
                }
            }
        }

        throw new InvalidOperationException($"No validation stage found for {condition}.");
    }

    private static T Read<T>(object target, string field)
    {
        return (T)target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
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
