using System;
using DG.Tweening;
using UnityEngine;

public class KeyFollower : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float followDuration = 0.14f;
    [SerializeField, Min(0.01f)] private float womholeDisappearDuration = 0.1f;
    [SerializeField, Min(0.01f)] private float womholeAppearDuration = 0.18f;
    [SerializeField, Min(0.01f)] private float deliveryDuration = 0.2f;
    [SerializeField] private Transform halo;

    private Transform visualRoot;
    private Vector3 restingScale;
    private Quaternion restingRotation;
    private Tween visualTween;
    private Vector3 haloScale;
    private Tween haloPulse;

    private void Awake()
    {
        visualRoot = transform.Find("Visual");
        if (visualRoot == null)
            visualRoot = transform;

        restingScale = visualRoot.localScale;
        restingRotation = visualRoot.localRotation;
        if (halo != null)
            haloScale = halo.localScale;
    }

    private void OnEnable()
    {
        if (halo != null)
            haloPulse = halo.DOScale(haloScale * 1.15f, 0.95f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
    }

    public void MoveTo(Vector3 position, bool teleport, Action completed = null)
    {
        transform.DOKill();
        if (teleport)
        {
            transform.position = position;
            StopVisualTween();
            visualRoot.localScale = Vector3.zero;
            visualRoot.localRotation = restingRotation * Quaternion.Euler(0f, 0f, -45f);
            Sequence arrival = DOTween.Sequence();
            visualTween = arrival;
            arrival.Append(visualRoot.DOScale(restingScale, womholeAppearDuration).SetEase(Ease.OutBack));
            arrival.Join(visualRoot.DOLocalRotateQuaternion(restingRotation, womholeAppearDuration));
            arrival.OnComplete(() =>
            {
                visualTween = null;
                completed?.Invoke();
            });
            return;
        }

        Tween movement = transform.DOMove(position, followDuration).SetEase(Ease.OutQuad);
        if (completed != null)
            movement.OnComplete(() => completed());
    }

    public void PlayWomholeDeparture()
    {
        StopVisualTween();
        Sequence departure = DOTween.Sequence();
        visualTween = departure;
        departure.Append(visualRoot.DOScale(Vector3.zero, womholeDisappearDuration).SetEase(Ease.InBack));
        departure.Join(visualRoot.DOLocalRotateQuaternion(
            restingRotation * Quaternion.Euler(0f, 0f, 65f), womholeDisappearDuration));
        departure.OnComplete(() => visualTween = null);
    }

    public void PlayDelivery(Action completed)
    {
        StopVisualTween();
        Sequence delivery = DOTween.Sequence();
        visualTween = delivery;
        delivery.Append(visualRoot.DOScale(restingScale * 1.18f, deliveryDuration * 0.3f).SetEase(Ease.OutQuad));
        delivery.Append(visualRoot.DOScale(Vector3.zero, deliveryDuration * 0.7f).SetEase(Ease.InBack));
        delivery.Join(visualRoot.DOLocalRotateQuaternion(
            restingRotation * Quaternion.Euler(0f, 0f, 100f), deliveryDuration * 0.7f));
        delivery.OnComplete(() =>
        {
            visualTween = null;
            completed?.Invoke();
        });
    }

    private void OnDisable()
    {
        haloPulse?.Kill();
        haloPulse = null;
        if (halo != null)
            halo.localScale = haloScale;
        transform.DOKill();
        StopVisualTween();
    }

    private void StopVisualTween()
    {
        visualTween?.Kill();
        visualTween = null;
        if (visualRoot == null)
            return;

        visualRoot.localScale = restingScale;
        visualRoot.localRotation = restingRotation;
    }
}
