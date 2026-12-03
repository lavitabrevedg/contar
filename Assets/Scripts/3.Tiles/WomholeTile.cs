using DG.Tweening;
using UnityEngine;

public class WomholeTile : BaseTile
{
    private Vector3 restingScale;
    private Quaternion restingRotation;
    private Sequence travelSequence;

    public override void Init(SerializedTile data)
    {
        restingScale = transform.localScale;
        restingRotation = transform.localRotation;
    }

    public void PlayTravelFeedback(bool isArrival = false)
    {
        travelSequence?.Kill();
        transform.localScale = restingScale;
        transform.localRotation = restingRotation;
        travelSequence = DOTween.Sequence();
        if (isArrival)
            travelSequence.AppendInterval(0.1f);

        travelSequence.Append(transform.DOScale(restingScale * 0.7f, 0.1f).SetEase(Ease.InQuad));
        travelSequence.Join(transform.DOLocalRotateQuaternion(
            restingRotation * Quaternion.Euler(0f, 0f, isArrival ? -55f : 55f), 0.1f));
        travelSequence.Append(transform.DOScale(restingScale, 0.24f).SetEase(Ease.OutBack));
        travelSequence.Join(transform.DOLocalRotateQuaternion(restingRotation, 0.24f).SetEase(Ease.OutCubic));
        travelSequence.OnComplete(() => travelSequence = null);
    }

    protected override void OnDisable()
    {
        travelSequence?.Kill();
        travelSequence = null;
        transform.localScale = restingScale;
        transform.localRotation = restingRotation;
        base.OnDisable();
    }
}
