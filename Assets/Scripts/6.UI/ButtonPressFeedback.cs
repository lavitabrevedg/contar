using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private RectTransform feedbackTarget;
    [SerializeField, Range(0.5f, 1f)] private float pressedScale = 0.92f;
    [SerializeField, Range(1f, 1.25f)] private float releaseScale = 1.04f;
    [SerializeField, Min(0.01f)] private float pressDuration = 0.08f;
    [SerializeField, Min(0.01f)] private float releaseDuration = 0.1f;
    [SerializeField, Min(0.01f)] private float restoreDuration = 0.12f;

    private Button button;
    private Vector3 restingScale;
    private Tween scaleTween;
    private bool isPressed;

    private void Awake()
    {
        ResolveReferences();
        CacheRestingScale();
    }

    private void OnEnable()
    {
        ResolveReferences();
        CacheRestingScale();
    }

    private void OnDisable()
    {
        RestoreImmediately();
    }

    private void OnDestroy()
    {
        KillTween();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || button == null || !button.IsInteractable())
            return;

        isPressed = true;
        TweenScale(restingScale * pressedScale, pressDuration, Ease.OutQuad);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || !isPressed)
            return;

        isPressed = false;
        PlayReleaseFeedback();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!isPressed)
            return;

        isPressed = false;
        TweenScale(restingScale, restoreDuration, Ease.OutQuad);
    }

    private void ResolveReferences()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (feedbackTarget == null)
            feedbackTarget = transform as RectTransform;
    }

    private void CacheRestingScale()
    {
        if (feedbackTarget != null)
            restingScale = feedbackTarget.localScale;
    }

    private void PlayReleaseFeedback()
    {
        if (feedbackTarget == null)
            return;

        KillTween();
        Sequence releaseSequence = DOTween.Sequence();
        releaseSequence.SetUpdate(true);
        releaseSequence.SetTarget(feedbackTarget);
        releaseSequence.Append(
            feedbackTarget.DOScale(restingScale * releaseScale, releaseDuration)
                .SetEase(Ease.OutQuad));
        releaseSequence.Append(
            feedbackTarget.DOScale(restingScale, restoreDuration)
                .SetEase(Ease.OutBack));
        scaleTween = releaseSequence;
    }

    private void TweenScale(Vector3 targetScale, float duration, Ease ease)
    {
        if (feedbackTarget == null)
            return;

        KillTween();
        scaleTween = feedbackTarget.DOScale(targetScale, duration)
            .SetEase(ease)
            .SetUpdate(true)
            .SetTarget(feedbackTarget);
    }

    private void RestoreImmediately()
    {
        isPressed = false;
        KillTween();

        if (feedbackTarget != null)
            feedbackTarget.localScale = restingScale;
    }

    private void KillTween()
    {
        if (scaleTween == null)
            return;

        scaleTween.Kill(false);
        scaleTween = null;
    }
}
