using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

public sealed class SwipeTutorialView : MonoBehaviour
{
    private const float HandSize = 260f;
    private const float TravelDistance = 600f;
    private const float DragDuration = 0.75f;

    [SerializeField] private UnityEngine.UI.Image handImage;
    [SerializeField] private TMP_Text instructionText;

    private readonly LocalizedString localizedInstruction = new LocalizedString("UI", "Tutorial.Swipe");
    private Sequence handSequence;

    private void OnEnable()
    {
        localizedInstruction.StringChanged += SetInstruction;
    }

    private void OnDisable()
    {
        localizedInstruction.StringChanged -= SetInstruction;
        handSequence?.Kill();
        handSequence = null;
    }

    public bool Show(Vector2Int swipeDirection)
    {
        if (handImage == null || instructionText == null || swipeDirection == Vector2Int.zero)
            return false;

        Vector2 direction = ((Vector2)swipeDirection).normalized;
        Vector2 gestureCenter = new Vector2(0f, 80f);
        Vector2 start = gestureCenter - direction * (TravelDistance * 0.5f);
        Vector2 end = gestureCenter + direction * (TravelDistance * 0.5f);
        Vector2 pressOffset = new Vector2(0f, -10f);
        RectTransform handRect = handImage.rectTransform;
        handSequence?.Kill();
        gameObject.SetActive(true);
        handRect.sizeDelta = Vector2.one * HandSize;
        handRect.anchoredPosition = start;
        handRect.localScale = Vector3.one;
        Color color = handImage.color;
        color.a = 0f;
        handImage.color = color;

        handSequence = DOTween.Sequence();
        handSequence.Append(handImage.DOFade(1f, 0.15f));
        handSequence.Append(handRect.DOScale(0.88f, 0.12f).SetEase(Ease.OutQuad));
        handSequence.Join(handRect.DOAnchorPos(start + pressOffset, 0.12f));
        handSequence.Append(handRect.DOAnchorPos(end + pressOffset, DragDuration).SetEase(Ease.InOutSine));
        handSequence.Append(handRect.DOScale(1f, 0.12f).SetEase(Ease.OutBack));
        handSequence.Join(handRect.DOAnchorPos(end, 0.12f));
        handSequence.Append(handImage.DOFade(0f, 0.18f));
        handSequence.AppendInterval(0.35f);
        handSequence.SetLoops(-1, LoopType.Restart);
        handSequence.SetUpdate(true);
        return true;
    }

    private void SetInstruction(string text)
    {
        instructionText.text = text;
    }
}
