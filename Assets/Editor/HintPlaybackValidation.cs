using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class HintPlaybackValidation
{
    private const string SessionKey = "Contar.TestHintPlayback";
    private static IEnumerator checks;
    private static double deadline;

    static HintPlaybackValidation()
    {
        EditorApplication.playModeStateChanged += ModeChanged;
        SceneManager.sceneLoaded += SelectValidationStage;
    }

    private static void SelectValidationStage(Scene scene, LoadSceneMode mode)
    {
        if (SessionState.GetBool(SessionKey, false) && Application.isPlaying && scene.name == "InGameScene")
            GameManager.Instance.ProgressService.SetCurrentStage(34);
    }

    [MenuItem("Tools/Contar/Validate Hint Playback")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Leave Play Mode first.");
        SessionState.SetString(SessionKey + ".scene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/InGameScene.unity");
        SessionState.SetBool(SessionKey, true);
        EditorApplication.EnterPlaymode();
    }

    private static void ModeChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(SessionKey, false))
            return;
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            string path = SessionState.GetString(SessionKey + ".scene", "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseBool(SessionKey);
        }
        if (state != PlayModeStateChange.EnteredPlayMode)
            return;
        checks = Verify();
        deadline = EditorApplication.timeSinceStartup + 100;
        GameManager.Instance.StartCoroutine(ValidateFrames());
    }

    private static IEnumerator ValidateFrames()
    {
        while (true)
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException("Timed out during hint playback validation.");
                if (!checks.MoveNext())
                    break;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                break;
            }
            yield return null;
        }
        (checks as IDisposable)?.Dispose();
        EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Verify()
    {
        while (Time.frameCount < 10 || Time.unscaledTime < 4f)
            yield return null;
        GameManager game = GameManager.Instance;
        MapGenerator map = game.MapGenerator;
        Require(map.mapData == AssetDatabase.LoadAssetAtPath<MapData>("Assets/Data/Stages/Stage_035.asset"),
            "Stage 035 must start through the normal game flow before testing hints.");
        GameUIView view = UnityEngine.Object.FindFirstObjectByType<GameUIView>();
        SerializedObject fields = new SerializedObject(view);
        Button hint = (Button)fields.FindProperty("hintButton").objectReferenceValue;
        Button confirm = (Button)fields.FindProperty("hintConfirmButton").objectReferenceValue;
        Button cancel = (Button)fields.FindProperty("hintCancelButton").objectReferenceValue;
        GameObject dialog = (GameObject)fields.FindProperty("hintDialog").objectReferenceValue;
        yield return null;
        while (!hint.IsActive() || !hint.interactable)
            yield return null;

        yield return null;
        Click(hint);
        Require(dialog.activeInHierarchy, "Hint button did not open the card.");
        TMP_Text title = dialog.transform.Find("HintDialogPanel/HintDialogTitle").GetComponent<TMP_Text>();
        TMP_Text description = dialog.transform.Find("HintDialogPanel/HintDescription").GetComponent<TMP_Text>();
        Locale originalLocale = LocalizationSettings.SelectedLocale;
        try
        {
            foreach (string code in new string[] { "ko", "en" })
            {
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.GetLocale(code);
                string expected = code == "ko" ? "경로 힌트" : "Route hint";
                while (title.text != expected || !description.text.StartsWith(code == "ko" ? "광고" : "Watch"))
                    yield return null;
                Canvas.ForceUpdateCanvases();
                Require(!description.isTextOverflowing, "Description overflowed the card in " + code);
                int firstFrame = Time.frameCount;
                while (Time.frameCount < firstFrame + 2)
                    yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetTempPath(), "Contar-HintCard-" + code + ".png"));
                while (Time.frameCount < firstFrame + 6)
                    yield return null;
            }
        }
        finally
        {
            LocalizationSettings.SelectedLocale = originalLocale;
        }
        yield return null;
        Click(cancel);
        Require(!dialog.activeSelf, "Cancel did not dismiss the card.");
        yield return null;
        Click(hint);
        yield return null;
        Click(confirm);
        Require(map.IsHintPreviewPlaying && !dialog.activeSelf, "Reward did not start the preview.");
        int count = game.CurrentMoveCount;
        game.OnSwipe(map.CurrentHint.Direction);
        Require(count == game.CurrentMoveCount, "Preview consumed movement.");
        HashSet<int> shown = new HashSet<int>();
        int length = map.HintCount;
        HintArrowMotion motion = map.GetComponentInChildren<HintArrowMotion>();
        SpriteRenderer[] chevrons = motion.GetComponentsInChildren<SpriteRenderer>();
        SpriteRenderer front = chevrons.Single(sprite => sprite.name == "HintChevron");
        SpriteRenderer rear = chevrons.Single(sprite => sprite.name == "PushChevron");
        Sprite mint = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Effects/Hint/Generated/HintArrowMint.png");
        Sprite gold = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Effects/Hint/Generated/HintArrowGold.png");
        Require(mint != null && gold != null && rear.sprite == gold && front.sortingOrder > rear.sortingOrder,
            "Both arrow textures and a stable push drawing order are required.");
        LineRenderer glow = motion.GetComponentsInChildren<LineRenderer>().Single(line => line.name == "ArrivalGlow");
        float restingScale = front.transform.localScale.x;
        bool slid = false;
        bool compressed = false;
        bool vanished = false;
        bool arrivalLit = false;
        while (map.IsHintPreviewPlaying)
        {
            shown.Add(map.HintIndex);
            PuzzleRouteStep step = map.CurrentHint;
            Vector3 center = map.GridToWorld(step.HighlightPosition.x, step.HighlightPosition.y);
            if (step.WarpDestination.HasValue)
            {
                Vector2Int partner = step.WarpDestination.Value;
                vanished |= front.enabled && front.sprite == mint && front.transform.localScale.x < restingScale * 0.1f && !glow.enabled;
                arrivalLit |= !front.enabled && !rear.enabled && glow.enabled && glow.startColor.a > 0.4f
                    && Vector3.Distance(glow.transform.position, map.GridToWorld(partner.x, partner.y)) < 0.01f;
            }
            else if (step.PushesObstacle)
            {
                float separation = Mathf.Abs(rear.transform.localPosition.x);
                float glyphWidth = front.sprite.bounds.size.x * front.transform.localScale.x;
                Require(front.sprite == gold && rear.sprite == gold && front.color == Color.white && rear.color == Color.white,
                    "Push must show gold artwork without tinting its outline or highlight.");
                Require(separation >= glyphWidth * 0.85f, "The compressed gold arrows overlap too far.");
                bool atPress = front.enabled && rear.enabled && front.transform.localScale.x < restingScale * 0.76f;
                if (atPress && !compressed)
                    ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetTempPath(), "Contar-HintPushGold.png"));
                compressed |= atPress;
            }
            else
            {
                slid |= front.enabled && front.sprite == mint && front.color == Color.white && !rear.enabled && !glow.enabled
                    && Vector3.Distance(center, front.transform.position) < map.tileSize * 0.29f;
            }
            yield return null;
        }

        Require(slid && compressed && vanished && arrivalLit,
            $"Hint motion incomplete: slide={slid}, press={compressed}, vanish={vanished}, arrival={arrivalLit}.");
        Require(shown.Count == length && map.HintIndex == 0, "Preview missed a step or did not rewind.");
        bool pushed = false;
        bool warped = false;
        bool delivered = false;
        for (int index = 0; index < length - 1; index++)
        {
            PuzzleRouteStep step = map.CurrentHint;
            pushed |= step.PushesObstacle;
            warped |= step.WarpDestination.HasValue;
            delivered |= step.DeliversKey;
            game.OnSwipe(step.Direction);
            while (map.HasActiveHintRoute && map.HintIndex == index)
                yield return null;
            Require(map.HasActiveHintRoute && map.HintIndex == index + 1, "Guidance diverged from actual play.");
        }
        Require(pushed && warped && delivered, "Mixed stage did not exercise push, travel and delivery.");
        yield return null;
        Click((Button)fields.FindProperty("gameplayRetryButton").objectReferenceValue);
        Require(!map.HasActiveHintRoute, "Restart left a marker behind.");
        while (!hint.interactable)
            yield return null;
        yield return null;
        Click(hint);
        Require(map.IsHintPreviewPlaying && !dialog.activeSelf, "Retry requested another ad.");
        yield return null;
        Click(hint);
        Require(!map.IsHintPreviewPlaying && map.HintIndex == 0, "Skip did not reveal the first action.");
        game.SetStage(AssetDatabase.LoadAssetAtPath<MapData>("Assets/Data/Stages/Stage_032.asset"), 34);
        game.AddMoveCount(4);
        while (!hint.IsInteractable())
            yield return null;
        yield return null;
        Click(hint);
        yield return null;
        Click(hint);
        game.OnSwipe(Vector2Int.right);
        while (map.HintIndex != 1)
            yield return null;
        game.OnSwipe(Vector2Int.left);
        while (map.HintIndex != 0)
            yield return null;
        Require(map.HasActiveHintRoute && !map.IsHintPreviewPlaying && game.TrySolveCurrentState(out PuzzleSolveResult recalculated)
            && recalculated.Route[0].Direction == map.CurrentHint.Direction, "Deviation did not replan the next action.");
        game.RestartStage();
        while (!hint.IsInteractable())
            yield return null;
        yield return null;
        Click(hint);
        yield return null;
        Click(hint);
        game.OnSwipe(Vector2Int.right);
        while (map.HintIndex != 1)
            yield return null;
        game.OnSwipe(Vector2Int.left);
        while (!dialog.activeSelf)
            yield return null;
        Require(!map.HasActiveHintRoute && confirm.IsActive(), "Dead end did not offer restart.");
        yield return null;
        Click(confirm);
        Require(!dialog.activeSelf && game.CurrentMoveCount == map.mapData.startMoveCount, "Dead-end restart failed.");
        Debug.Log($"[HintPlaybackValidation] PASS: Stage 035, {length} preview steps, arrow slide, double-chevron compression, portal disappearance and destination glow, board input guard, pointer hit tests, cancel, reward, key delivery, retry, skip, both locales, solvable deviation and dead-end restart.");
    }

    private static void Click(Button button)
    {
        Canvas.ForceUpdateCanvases();
        RectTransform rect = (RectTransform)button.transform;
        Canvas canvas = button.GetComponentInParent<Canvas>().rootCanvas;
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        PointerEventData pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)),
            displayIndex = canvas.targetDisplay,
            button = PointerEventData.InputButton.Left
        };
        List<RaycastResult> hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        string hit = hits.Count == 0 ? "(none)" : hits[0].gameObject.name;
        Require(button.IsInteractable() && hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
            $"Pointer for {button.name} hit {hit}; interactable={button.IsInteractable()}, pos={pointer.position}, screen={Screen.width}x{Screen.height}, canvas={canvas.pixelRect}, frame={Time.frameCount}.");
        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

