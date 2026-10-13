using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

public class HintButtonGuidanceGraphic : MaskableGraphic
{
    private const int MoteCount = 9;
    private const float GoldenAngle = 2.39996323f;

    private Sprite particleSprite;
    private float cycleDuration;
    private float baseRadius;
    private float riseDistance;
    private bool isAnimating;

    public override Texture mainTexture
    {
        get
        {
            if (particleSprite == null)
                return base.mainTexture;

            return particleSprite.texture;
        }
    }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    private void Update()
    {
        if (isAnimating)
            SetVerticesDirty();
    }

    public void Initialize(
        Sprite nextParticleSprite,
        float nextCycleDuration,
        float nextBaseRadius,
        float nextRiseDistance)
    {
        particleSprite = nextParticleSprite;
        cycleDuration = Mathf.Max(0.1f, nextCycleDuration);
        baseRadius = Mathf.Max(1f, nextBaseRadius);
        riseDistance = Mathf.Max(0f, nextRiseDistance);
        SetMaterialDirty();
        SetVerticesDirty();
    }

    public void SetAnimating(bool shouldAnimate)
    {
        isAnimating = shouldAnimate;
        if (gameObject.activeSelf != shouldAnimate)
            gameObject.SetActive(shouldAnimate);

        if (shouldAnimate)
            SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (!isAnimating || particleSprite == null)
            return;

        Vector4 spriteUv = DataUtility.GetOuterUV(particleSprite);
        float elapsedCycles = Time.unscaledTime / cycleDuration;
        for (int moteIndex = 0; moteIndex < MoteCount; moteIndex++)
        {
            float phase = moteIndex / (float)MoteCount;
            float progress = Mathf.Repeat(elapsedCycles + phase, 1f);
            float pulse = Mathf.Sin(progress * Mathf.PI);
            float angle = moteIndex * GoldenAngle;
            float radius = baseRadius + Mathf.Sin(progress * Mathf.PI * 2f + angle) * 8f;
            Vector2 motePosition = new Vector2(
                Mathf.Cos(angle) * radius + Mathf.Sin(progress * Mathf.PI) * 7f,
                Mathf.Sin(angle) * radius * 0.62f + progress * riseDistance);
            float moteSize = Mathf.Lerp(15f, 30f, pulse);
            float alpha = Mathf.Pow(pulse, 1.35f) * 0.82f;
            Color moteColor = moteIndex % 3 == 0
                ? new Color(1f, 0.82f, 0.3f, alpha)
                : new Color(1f, 0.98f, 0.78f, alpha);
            float rotation = angle * Mathf.Rad2Deg + progress * 105f;
            AddMote(vertexHelper, motePosition, moteSize, rotation, moteColor, spriteUv);
        }
    }

    private static void AddMote(
        VertexHelper vertexHelper,
        Vector2 center,
        float size,
        float rotationDegrees,
        Color color,
        Vector4 spriteUv)
    {
        float halfSize = size * 0.5f;
        Quaternion rotation = Quaternion.Euler(0f, 0f, rotationDegrees);
        Vector2 bottomLeft = center + (Vector2)(rotation * new Vector3(-halfSize, -halfSize));
        Vector2 topLeft = center + (Vector2)(rotation * new Vector3(-halfSize, halfSize));
        Vector2 topRight = center + (Vector2)(rotation * new Vector3(halfSize, halfSize));
        Vector2 bottomRight = center + (Vector2)(rotation * new Vector3(halfSize, -halfSize));
        Color32 vertexColor = color;
        int vertexStartIndex = vertexHelper.currentVertCount;

        vertexHelper.AddVert(bottomLeft, vertexColor, new Vector2(spriteUv.x, spriteUv.y));
        vertexHelper.AddVert(topLeft, vertexColor, new Vector2(spriteUv.x, spriteUv.w));
        vertexHelper.AddVert(topRight, vertexColor, new Vector2(spriteUv.z, spriteUv.w));
        vertexHelper.AddVert(bottomRight, vertexColor, new Vector2(spriteUv.z, spriteUv.y));
        vertexHelper.AddTriangle(vertexStartIndex, vertexStartIndex + 1, vertexStartIndex + 2);
        vertexHelper.AddTriangle(vertexStartIndex + 2, vertexStartIndex + 3, vertexStartIndex);
    }
}
