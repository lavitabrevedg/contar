using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

[RequireComponent(typeof(TextMeshProUGUI))]
public sealed class HintGuideCaption : MonoBehaviour
{
    [SerializeField] private MapGenerator map;
    private TextMeshProUGUI caption;
    private AsyncOperationHandle<StringTable> tableRequest;
    private Locale locale;
    private int lastIndex = -1;
    private int lastCount;
    private bool lastPreview;
    private string lastAction;
    private string lastDirection;

    private void Awake()
    {
        caption = GetComponent<TextMeshProUGUI>();
    }

    private void LateUpdate()
    {
        if (!map.HasActiveHintRoute)
        {
            caption.enabled = false;
            lastIndex = -1;
            return;
        }

        Locale selected = LocalizationSettings.SelectedLocale;
        if (locale != selected || !tableRequest.IsValid())
        {
            locale = selected;
            tableRequest = LocalizationSettings.StringDatabase.GetTableAsync("UI", selected);
            lastIndex = -1;
        }
        if (!tableRequest.IsDone || tableRequest.Status != AsyncOperationStatus.Succeeded)
            return;

        PuzzleRouteStep step = map.CurrentHint;
        string action = step.PushesObstacle ? "Hint.Push" : step.WarpDestination.HasValue ? "Hint.Warp" :
            step.DeliversKey ? "Hint.Deliver" : "Hint.Move";
        string direction = step.Direction.x > 0 ? "Hint.Right" : step.Direction.x < 0 ? "Hint.Left" :
            step.Direction.y > 0 ? "Hint.Up" : "Hint.Down";
        string format = map.IsHintPreviewPlaying ? "Hint.Preview" : "Hint.Next";
        if (lastIndex == map.HintIndex && lastCount == map.HintCount && lastPreview == map.IsHintPreviewPlaying
            && lastAction == action && lastDirection == direction)
            return;

        lastIndex = map.HintIndex;
        lastCount = map.HintCount;
        lastPreview = map.IsHintPreviewPlaying;
        lastAction = action;
        lastDirection = direction;
        StringTable table = tableRequest.Result;
        caption.text = string.Format(table.GetEntry(format).Value, map.HintIndex + 1, map.HintCount,
            table.GetEntry(direction).Value, table.GetEntry(action).Value);
        caption.enabled = true;
    }
}

