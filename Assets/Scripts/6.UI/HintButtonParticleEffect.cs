using UnityEngine;

public class HintButtonParticleEffect : MonoBehaviour
{
    [SerializeField] private Sprite particleSprite;
    [SerializeField, Min(0f)] private float effectPadding = 180f;
    [SerializeField, Min(0.1f)] private float cycleDuration = 1.35f;
    [SerializeField, Min(1f)] private float baseRadius = 62f;
    [SerializeField, Min(0f)] private float riseDistance = 42f;

    private RectTransform hintButtonRect;
    private RectTransform effectRect;
    private HintButtonGuidanceGraphic guidanceGraphic;
    private bool isPlaying;

    private void Awake()
    {
        hintButtonRect = transform as RectTransform;
        EnsureEffectGraphic();
        ApplyPlaybackState();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
            return;

        EnsureEffectGraphic();
        UpdateEffectRect();
        ApplyPlaybackState();
    }

    private void OnDisable()
    {
        if (guidanceGraphic != null)
            guidanceGraphic.SetAnimating(false);
    }

    private void OnDestroy()
    {
        if (guidanceGraphic == null)
            return;

        GameObject effectObject = guidanceGraphic.gameObject;
        guidanceGraphic = null;
        effectRect = null;
        Destroy(effectObject);
    }

    private void LateUpdate()
    {
        if (!isPlaying || guidanceGraphic == null)
            return;

        UpdateEffectRect();
    }

    public void SetPlaying(bool shouldPlay)
    {
        isPlaying = shouldPlay;
        if (!Application.isPlaying)
            return;

        EnsureEffectGraphic();
        ApplyPlaybackState();
    }

    private void EnsureEffectGraphic()
    {
        if (guidanceGraphic != null || hintButtonRect == null || particleSprite == null)
            return;

        GameObject effectObject = new GameObject(
            "HintButtonGuidanceGraphic",
            typeof(RectTransform),
            typeof(CanvasRenderer));
        effectObject.layer = gameObject.layer;
        effectObject.SetActive(false);

        effectRect = effectObject.GetComponent<RectTransform>();
        effectRect.SetParent(hintButtonRect.parent, false);
        effectRect.SetSiblingIndex(hintButtonRect.GetSiblingIndex());

        guidanceGraphic = effectObject.AddComponent<HintButtonGuidanceGraphic>();
        guidanceGraphic.Initialize(particleSprite, cycleDuration, baseRadius, riseDistance);
        UpdateEffectRect();
    }

    private void ApplyPlaybackState()
    {
        if (guidanceGraphic == null)
            return;

        bool shouldAnimate = isPlaying && isActiveAndEnabled;
        if (shouldAnimate)
            UpdateEffectRect();

        guidanceGraphic.SetAnimating(shouldAnimate);
    }

    private void UpdateEffectRect()
    {
        if (effectRect == null || hintButtonRect == null)
            return;

        effectRect.anchorMin = hintButtonRect.anchorMin;
        effectRect.anchorMax = hintButtonRect.anchorMax;
        effectRect.pivot = new Vector2(0.5f, 0.5f);
        effectRect.localRotation = hintButtonRect.localRotation;
        effectRect.localScale = hintButtonRect.localScale;
        effectRect.sizeDelta = new Vector2(
            hintButtonRect.rect.width + effectPadding,
            hintButtonRect.rect.height + effectPadding);
        effectRect.position = hintButtonRect.TransformPoint(hintButtonRect.rect.center);
    }
}
