using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

public class ExitConditionIntroController : MonoBehaviour
{
    private const string UiStringTableName = "UI";
    private const string OddConditionKey = "Text.ExitCondition_Odd";
    private const string EvenConditionKey = "Text.ExitCondition_Even";

    [Header("Effect Assets")]
    [SerializeField] private GameObject travelLightPrefab;
    [SerializeField] private GameObject impactEffectPrefab;
    [SerializeField] private Sprite travelLightSprite;
    [SerializeField] private Sprite impactSprite;
    [SerializeField] private int effectSortingOrder = 30;
    [SerializeField] private float travelLightScale = 0.35f;
    [SerializeField] private float impactEffectScale = 0.32f;

    [Header("Text Presentation")]
    [SerializeField] private Color introTextColor = new Color(1f, 0.9f, 0.35f, 1f);
    [SerializeField] private float introTextFontSize = 128f;
    [SerializeField] private float introTextAppearDuration = 0.12f;
    [SerializeField] private float introTextHoldDuration = 0.18f;
    [SerializeField] private float introTextTravelDuration = 0.4f;
    [SerializeField] private float introTextStartScale = 0.65f;
    [SerializeField] private float introTextEndScale = 0.55f;

    [Header("Exit Tile Presentation")]
    [SerializeField] private float lightTravelDuration = 0.35f;
    [SerializeField] private float impactDuration = 0.24f;
    [SerializeField] private float impactScale = 1.2f;
    [SerializeField] private float tileShakeDuration = 0.2f;
    [SerializeField] private float tileShakeStrength = 0.08f;

    private readonly LocalizedString conditionLocalizedString = new LocalizedString(UiStringTableName, OddConditionKey);
    private TMP_Text introText;
    private CanvasGroup introCanvasGroup;
    private RectTransform introRectTransform;
    private TMP_Text hudText;
    private ExitTile exitTile;
    private Action completed;
    private Sequence introSequence;
    private GameObject travelLightInstance;
    private GameObject impactEffectInstance;
    private Color hudTextDefaultColor;
    private bool isHudTextColorCached;
    private bool isAwaitingLocalizedText;
    private bool isTextTravelComplete;
    private bool isExitEffectComplete;

    private void Awake()
    {
        conditionLocalizedString.StringChanged += OnConditionTextChanged;
    }

    private void OnDisable()
    {
        StopPresentation(true);
    }

    private void OnDestroy()
    {
        conditionLocalizedString.StringChanged -= OnConditionTextChanged;
    }

    public void Stop()
    {
        StopPresentation(true);
    }

    public bool Play(ExitCondition condition, TMP_Text nextHudText, ExitTile nextExitTile, Action onCompleted)
    {
        if (condition == ExitCondition.Free || nextHudText == null || nextExitTile == null)
            return false;

        StopPresentation(true);
        hudText = nextHudText;
        exitTile = nextExitTile;
        completed = onCompleted;
        CacheHudTextColor();
        EnsureIntroText();

        if (introText == null || introCanvasGroup == null || introRectTransform == null)
        {
            completed = null;
            SetHudTextVisible(true);
            return false;
        }

        introText.font = hudText.font;
        introText.fontSharedMaterial = hudText.fontSharedMaterial;
        introText.fontStyle = hudText.fontStyle;
        introText.color = introTextColor;
        introText.fontSize = introTextFontSize;
        SetHudTextVisible(false);

        conditionLocalizedString.SetReference(UiStringTableName, GetConditionKey(condition));
        isAwaitingLocalizedText = true;
        conditionLocalizedString.RefreshString();
        return true;
    }

    private void OnConditionTextChanged(string localizedText)
    {
        if (!isAwaitingLocalizedText)
            return;

        isAwaitingLocalizedText = false;
        if (introText == null)
        {
            CompletePresentation();
            return;
        }

        introText.text = localizedText;
        StartPresentation();
    }

    private void EnsureIntroText()
    {
        if (introText != null)
            return;

        Canvas parentCanvas = hudText == null ? null : hudText.canvas;
        if (parentCanvas == null)
            return;

        GameObject introObject = new GameObject(
            "ExitConditionIntro",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI),
            typeof(CanvasGroup));
        introObject.transform.SetParent(parentCanvas.transform, false);
        introObject.transform.SetAsLastSibling();

        introRectTransform = introObject.GetComponent<RectTransform>();
        introRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        introRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        introRectTransform.sizeDelta = new Vector2(1000f, 240f);
        introText = introObject.GetComponent<TextMeshProUGUI>();
        introText.alignment = TextAlignmentOptions.Center;
        introText.raycastTarget = false;
        introCanvasGroup = introObject.GetComponent<CanvasGroup>();
        introCanvasGroup.blocksRaycasts = false;
        introCanvasGroup.interactable = false;
        introObject.SetActive(false);
    }

    private void StartPresentation()
    {
        if (introText == null || introCanvasGroup == null || introRectTransform == null || hudText == null || exitTile == null)
        {
            CompletePresentation();
            return;
        }

        introText.gameObject.SetActive(true);
        introText.transform.SetAsLastSibling();
        introRectTransform.anchoredPosition = Vector2.zero;
        introRectTransform.localScale = Vector3.one * Mathf.Max(0.01f, introTextStartScale);
        introCanvasGroup.alpha = 0f;
        isTextTravelComplete = false;
        isExitEffectComplete = false;
        exitTile.ShowBaseVisual();

        Vector2 hudTargetPosition = GetHudTargetPosition();
        introSequence = DOTween.Sequence();
        introSequence.SetUpdate(true);
        introSequence.SetTarget(this);
        introSequence.Append(introCanvasGroup.DOFade(1f, Mathf.Max(0.01f, introTextAppearDuration)));
        introSequence.Join(
            introRectTransform.DOScale(Vector3.one, Mathf.Max(0.01f, introTextAppearDuration))
                .SetEase(Ease.OutBack));
        introSequence.AppendInterval(Mathf.Max(0f, introTextHoldDuration));
        introSequence.AppendCallback(StartTravelLight);
        introSequence.Append(
            introRectTransform.DOAnchorPos(hudTargetPosition, Mathf.Max(0.01f, introTextTravelDuration))
                .SetEase(Ease.InQuad));
        introSequence.Join(
            introRectTransform.DOScale(
                Vector3.one * Mathf.Max(0.01f, introTextEndScale),
                Mathf.Max(0.01f, introTextTravelDuration))
                .SetEase(Ease.InQuad));
        introSequence.Join(introCanvasGroup.DOFade(0f, Mathf.Max(0.01f, introTextTravelDuration)));
        introSequence.OnComplete(() =>
        {
            isTextTravelComplete = true;
            TryCompletePresentation();
        });
    }

    private void StartTravelLight()
    {
        if (exitTile == null)
            return;

        Vector3 startPosition = GetHudWorldPosition();
        Vector3 targetPosition = exitTile.transform.position;
        travelLightInstance = CreateEffectInstance(
            travelLightPrefab,
            travelLightSprite,
            "ExitConditionTravelLight",
            startPosition,
            travelLightScale);
        if (travelLightInstance == null)
        {
            RevealExitTile();
            return;
        }

        Vector2 travelDirection = targetPosition - startPosition;
        if (travelDirection.sqrMagnitude > 0.0001f)
        {
            float travelAngle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
            travelLightInstance.transform.rotation = Quaternion.Euler(0f, 0f, travelAngle);
        }

        travelLightInstance.transform.DOMove(targetPosition, Mathf.Max(0.01f, lightTravelDuration))
            .SetEase(Ease.InOutSine)
            .SetUpdate(true)
            .SetTarget(this)
            .OnComplete(() =>
            {
                DestroyEffectInstance(travelLightInstance);
                travelLightInstance = null;
                RevealExitTile();
            });
    }

    private void RevealExitTile()
    {
        if (exitTile == null)
            return;

        exitTile.RevealConditionVisual();
        exitTile.transform.DOKill();
        Sequence exitEffectSequence = DOTween.Sequence();
        exitEffectSequence.SetUpdate(true);
        exitEffectSequence.SetTarget(this);
        exitEffectSequence.Append(exitTile.transform.DOShakePosition(
                Mathf.Max(0.01f, tileShakeDuration),
                new Vector3(Mathf.Max(0f, tileShakeStrength), 0f, 0f),
                12,
                90f));

        impactEffectInstance = CreateEffectInstance(
            impactEffectPrefab,
            impactSprite,
            "ExitConditionImpact",
            exitTile.transform.position,
            impactEffectScale);
        if (impactEffectInstance != null)
        {
            impactEffectInstance.transform.localScale = Vector3.zero;
            exitEffectSequence.Join(impactEffectInstance.transform.DOScale(
                    Vector3.one * Mathf.Max(0.01f, impactEffectScale * impactScale),
                    Mathf.Max(0.01f, impactDuration))
                .SetEase(Ease.OutBack)
                .OnComplete(() =>
                {
                    DestroyEffectInstance(impactEffectInstance);
                    impactEffectInstance = null;
                }));
        }

        exitEffectSequence.OnComplete(() =>
        {
            isExitEffectComplete = true;
            TryCompletePresentation();
        });
    }

    private GameObject CreateEffectInstance(
        GameObject effectPrefab,
        Sprite effectSprite,
        string effectName,
        Vector3 position,
        float effectScale)
    {
        if (effectPrefab != null)
        {
            GameObject prefabInstance = Instantiate(effectPrefab, position, Quaternion.identity);
            prefabInstance.transform.localScale = Vector3.one * Mathf.Max(0.01f, effectScale);
            return prefabInstance;
        }

        if (effectSprite == null)
            return null;

        GameObject effectObject = new GameObject(effectName);
        effectObject.transform.position = position;
        effectObject.transform.localScale = Vector3.one * Mathf.Max(0.01f, effectScale);
        SpriteRenderer spriteRenderer = effectObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = effectSprite;
        spriteRenderer.sortingOrder = effectSortingOrder;
        return effectObject;
    }

    private Vector2 GetHudTargetPosition()
    {
        Canvas canvas = hudText == null ? null : hudText.canvas;
        RectTransform canvasRectTransform = canvas == null ? null : canvas.transform as RectTransform;
        if (canvasRectTransform == null || hudText == null)
            return Vector2.zero;

        Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(canvasCamera, hudText.rectTransform.position);
        Vector2 localPosition;
        bool converted = RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRectTransform,
            screenPosition,
            canvasCamera,
            out localPosition);
        return converted ? localPosition : Vector2.zero;
    }

    private Vector3 GetHudWorldPosition()
    {
        if (hudText == null || exitTile == null)
            return Vector3.zero;

        Camera worldCamera = Camera.main;
        if (worldCamera == null)
            return exitTile.transform.position;

        Canvas canvas = hudText.canvas;
        Camera canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(canvasCamera, hudText.rectTransform.position);
        Ray screenRay = worldCamera.ScreenPointToRay(screenPosition);
        Plane boardPlane = new Plane(Vector3.forward, exitTile.transform.position);
        float rayDistance;
        if (!boardPlane.Raycast(screenRay, out rayDistance))
            return exitTile.transform.position;

        return screenRay.GetPoint(rayDistance);
    }

    private void CacheHudTextColor()
    {
        if (hudText == null || isHudTextColorCached)
            return;

        hudTextDefaultColor = hudText.color;
        isHudTextColorCached = true;
    }

    private void SetHudTextVisible(bool isVisible)
    {
        if (hudText == null)
            return;

        CacheHudTextColor();
        Color textColor = hudTextDefaultColor;
        textColor.a = isVisible ? hudTextDefaultColor.a : 0f;
        hudText.color = textColor;
    }

    private void TryCompletePresentation()
    {
        if (isTextTravelComplete && isExitEffectComplete)
            CompletePresentation();
    }

    private void CompletePresentation()
    {
        Action completion = completed;
        completed = null;
        isAwaitingLocalizedText = false;
        SetHudTextVisible(true);
        if (introText != null)
            introText.gameObject.SetActive(false);

        introSequence = null;
        completion?.Invoke();
    }

    private void StopPresentation(bool revealExitTile)
    {
        isAwaitingLocalizedText = false;
        completed = null;
        if (introSequence != null)
        {
            introSequence.Kill(false);
            introSequence = null;
        }

        DOTween.Kill(this);
        DestroyEffectInstance(travelLightInstance);
        DestroyEffectInstance(impactEffectInstance);
        travelLightInstance = null;
        impactEffectInstance = null;
        if (introText != null)
            introText.gameObject.SetActive(false);

        if (revealExitTile && exitTile != null)
            exitTile.RevealConditionVisual();

        SetHudTextVisible(true);
    }

    private static void DestroyEffectInstance(GameObject effectInstance)
    {
        if (effectInstance != null)
            Destroy(effectInstance);
    }

    private static string GetConditionKey(ExitCondition condition)
    {
        switch (condition)
        {
            case ExitCondition.EvenOnly:
                return EvenConditionKey;
            case ExitCondition.OddOnly:
                return OddConditionKey;
            default:
                return OddConditionKey;
        }
    }
}
