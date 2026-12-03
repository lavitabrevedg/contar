using System;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

public sealed class TutorialDialogView : MonoBehaviour
{
    private const float SafeMargin = 24f;
    private const float PointerGap = 12f;
    private const float FocusSize = 170f;
    private static readonly Vector2 panelSize = new Vector2(600f, 266f);

    [SerializeField] private TMP_Text messageText;
    [SerializeField] private UnityEngine.UI.Button advanceButton;
    [SerializeField] private RectTransform panelRect;
    [SerializeField] private UnityEngine.UI.Image panelImage;
    [SerializeField] private TutorialSpotlightGraphic spotlight;

    private readonly LocalizedString localizedMessage = new LocalizedString("UI", "Tutorial.PositiveMoveTile");
    private RectTransform dialogRect;
    private Canvas canvas;
    private Camera worldCamera;
    private Transform target;

    public event Action Advanced;

    private void Awake()
    {
        dialogRect = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        advanceButton.onClick.AddListener(NotifyAdvanced);
        localizedMessage.StringChanged += SetMessage;
    }

    private void OnDisable()
    {
        advanceButton.onClick.RemoveListener(NotifyAdvanced);
        localizedMessage.StringChanged -= SetMessage;
    }

    public bool Show(string messageKey, Transform targetTransform)
    {
        if (targetTransform == null || messageText == null || advanceButton == null
            || panelRect == null || panelImage == null || spotlight == null)
        {
            return false;
        }

        target = targetTransform;
        localizedMessage.SetReference("UI", messageKey);
        gameObject.SetActive(true);
        localizedMessage.RefreshString();
        return UpdateLayout();
    }

    private void LateUpdate()
    {
        UpdateLayout();
    }

    private bool UpdateLayout()
    {
        if (worldCamera == null)
            worldCamera = Camera.main;

        if (target == null || worldCamera == null)
            return false;

        Camera canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
        Vector3 screenPosition = worldCamera.WorldToScreenPoint(target.position);
        if (screenPosition.z < 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                dialogRect, screenPosition, canvasCamera, out Vector2 localPosition))
        {
            return false;
        }

        panelRect.sizeDelta = panelSize;
        TutorialPanelPlacement placement = TutorialPanelLayout.Calculate(
            dialogRect.rect, localPosition, panelSize, SafeMargin, PointerGap);
        panelRect.anchoredPosition = placement.Position;
        panelImage.rectTransform.localScale = placement.IsAboveTarget ? Vector3.one : new Vector3(1f, -1f, 1f);
        spotlight.SetFocus(new Rect(
            localPosition.x - FocusSize * 0.5f, localPosition.y - FocusSize * 0.5f, FocusSize, FocusSize));
        return true;
    }

    private void SetMessage(string text)
    {
        messageText.text = text;
    }

    private void NotifyAdvanced()
    {
        Advanced?.Invoke();
    }
}
