using System;
using DG.Tweening;
using UnityEngine;

public class NumberObstacleFeedback : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float compressDuration = 0.04f;
    [SerializeField, Min(0.01f)] private float travelDuration = 0.11f;
    [SerializeField, Min(0.01f)] private float settleDuration = 0.07f;
    [SerializeField, Range(0.1f, 0.9f)] private float destructionTravelRatio = 0.42f;
    [SerializeField, Range(1, 20)] private int departureParticleCount = 6;
    [SerializeField, Range(1, 20)] private int impactParticleCount = 9;
    [SerializeField] private Color departureParticleColor = new Color(0.78f, 0.68f, 1f, 0.9f);
    [SerializeField] private Color impactParticleColor = new Color(1f, 0.88f, 0.42f, 0.95f);

    private Sequence pushSequence;
    private ParticleSystem departureParticles;
    private ParticleSystem impactParticles;
    private Vector3 restingScale;

    private void Awake()
    {
        restingScale = transform.localScale;
        departureParticles = CreateParticleSystem("PushDepartureParticles", departureParticleColor, 22);
        impactParticles = CreateParticleSystem("PushImpactParticles", impactParticleColor, 23);
    }

    private void OnDisable()
    {
        KillFeedback();
    }

    private void OnDestroy()
    {
        KillFeedback();
    }

    public void PlayPush(
        Vector3 targetWorldPosition,
        Vector2Int direction,
        bool destroyOnImpact,
        Action impact,
        Action completed)
    {
        KillFeedback();
        if (restingScale == Vector3.zero)
            restingScale = Vector3.one;

        Vector3 startPosition = transform.position;
        Vector3 travelTarget = destroyOnImpact
            ? Vector3.Lerp(startPosition, targetWorldPosition, destructionTravelRatio)
            : targetWorldPosition;
        bool isHorizontal = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y);
        Vector3 compressedScale = isHorizontal
            ? new Vector3(restingScale.x * 0.9f, restingScale.y * 1.08f, restingScale.z)
            : new Vector3(restingScale.x * 1.08f, restingScale.y * 0.9f, restingScale.z);
        Vector3 stretchedScale = isHorizontal
            ? new Vector3(restingScale.x * 1.07f, restingScale.y * 0.95f, restingScale.z)
            : new Vector3(restingScale.x * 0.95f, restingScale.y * 1.07f, restingScale.z);

        PlayParticles(departureParticles, startPosition, departureParticleCount);

        pushSequence = DOTween.Sequence();
        pushSequence.SetTarget(this);
        pushSequence.Append(transform.DOScale(compressedScale, compressDuration).SetEase(Ease.OutQuad));
        pushSequence.Append(transform.DOMove(travelTarget, travelDuration).SetEase(Ease.OutQuad));
        pushSequence.Join(transform.DOScale(stretchedScale, travelDuration).SetEase(Ease.OutSine));
        pushSequence.AppendCallback(() =>
        {
            PlayParticles(impactParticles, transform.position, impactParticleCount);
            impact?.Invoke();
        });

        if (!destroyOnImpact)
        {
            pushSequence.Append(transform.DOScale(compressedScale, compressDuration).SetEase(Ease.OutQuad));
            pushSequence.Append(transform.DOScale(restingScale, settleDuration).SetEase(Ease.OutBack));
        }

        pushSequence.OnComplete(() =>
        {
            pushSequence = null;
            completed?.Invoke();
        });
    }

    private ParticleSystem CreateParticleSystem(string objectName, Color particleColor, int sortingOrder)
    {
        GameObject particleObject = new GameObject(objectName, typeof(ParticleSystem));
        particleObject.transform.SetParent(transform, false);

        ParticleSystem particleSystem = particleObject.GetComponent<ParticleSystem>();
        particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particleSystem.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startColor = particleColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 24;

        ParticleSystem.EmissionModule emission = particleSystem.emission;
        emission.enabled = false;

        ParticleSystem.ShapeModule shape = particleSystem.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.11f;

        ParticleSystem.VelocityOverLifetimeModule velocity = particleSystem.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient alphaGradient = new Gradient();
        alphaGradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.12f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = alphaGradient;

        ParticleSystemRenderer particleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
        particleRenderer.sortingOrder = sortingOrder;
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        return particleSystem;
    }

    private void PlayParticles(ParticleSystem particleSystem, Vector3 worldPosition, int particleCount)
    {
        if (particleSystem == null)
            return;

        particleSystem.transform.position = worldPosition;
        particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particleSystem.Emit(particleCount);
    }

    private void KillFeedback()
    {
        if (pushSequence != null)
        {
            pushSequence.Kill();
            pushSequence = null;
        }

        transform.DOKill();
        if (restingScale != Vector3.zero)
            transform.localScale = restingScale;

        if (departureParticles != null)
            departureParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        if (impactParticles != null)
            impactParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
