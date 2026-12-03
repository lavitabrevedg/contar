using UnityEngine;

public sealed class HintArrowMotion : MonoBehaviour
{
    private static readonly Color PortalColor = new Color(1f, 0.72f, 1f);
    [SerializeField] private SpriteRenderer front;
    [SerializeField] private SpriteRenderer rear;
    private Sprite mint;
    private LineRenderer arrival;
    private ParticleSystemRenderer[] lights;
    private float tileSize;
    private float artworkScale;
    private PuzzleRouteStep step;
    private Vector3 entry;
    private Vector3 destination;
    private Vector3 stepVector;

    public void Initialize(Material material, int sortingOrder, float tileSize)
    {
        this.tileSize = tileSize;
        lights = GetComponentsInChildren<ParticleSystemRenderer>();
        foreach (ParticleSystemRenderer light in lights)
            light.sortingOrder = sortingOrder;

        mint = front.sprite;
        artworkScale = tileSize * 0.44f / mint.bounds.size.y;
        front.sortingOrder = sortingOrder + 2;
        rear.sortingOrder = sortingOrder + 1;
        Vector3[] ring = new Vector3[32];
        for (int index = 0; index < ring.Length; index++)
        {
            float angle = index * 2f * Mathf.PI / ring.Length;
            ring[index] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * tileSize * 0.42f;
        }
        arrival = CreateLine("ArrivalGlow", material, sortingOrder + 1, ring);
        arrival.loop = true;
    }

    private LineRenderer CreateLine(string name, Material material, int order, Vector3[] points)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(transform, false);
        LineRenderer line = child.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.sharedMaterial = material;
        line.sortingOrder = order;
        line.widthMultiplier = tileSize * 0.064f;
        line.numCornerVertices = 3;
        line.numCapVertices = 3;
        line.positionCount = points.Length;
        line.SetPositions(points);
        return line;
    }

    public void Begin(PuzzleRouteStep nextStep, Vector3 entryCenter, Vector3 destinationCenter)
    {
        step = nextStep;
        entry = entryCenter;
        destination = destinationCenter;
        stepVector = (Vector3)(Vector2)step.Direction * tileSize;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(step.Direction.y, step.Direction.x) * Mathf.Rad2Deg);
        front.sprite = step.PushesObstacle ? rear.sprite : mint;
        front.transform.localScale = Vector3.one * artworkScale;
        front.enabled = true;
        rear.enabled = step.PushesObstacle;
        arrival.enabled = false;
        SetLights(!step.WarpDestination.HasValue);
        Sample(0f);
    }

    public void Sample(float progress)
    {
        if (step.WarpDestination.HasValue)
        {
            SamplePortal(progress);
            return;
        }

        float stroke = Mathf.SmoothStep(0f, 1f, Mathf.Sin(progress * Mathf.PI));
        transform.position = entry + stepVector * (-0.40f + 0.16f * stroke);
        if (!step.PushesObstacle)
            return;

        Vector3 squash = new Vector3(1f - 0.28f * stroke, 1f + 0.10f * stroke, 1f);
        front.transform.localScale = rear.transform.localScale = squash * artworkScale;
        rear.transform.localPosition = Vector3.left * (tileSize * Mathf.Lerp(0.28f, 0.21f, stroke));
    }

    private void SamplePortal(float progress)
    {
        bool atDestination = progress >= 0.5f;
        front.enabled = !atDestination;
        arrival.enabled = atDestination;
        SetLights(atDestination);
        if (!atDestination)
        {
            float disappear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.46f, progress));
            transform.position = entry - stepVector * (0.36f * (1f - disappear));
            front.transform.localScale = Vector3.one * (artworkScale * (1f - disappear));
            return;
        }

        transform.position = destination;
        float pulse = (progress - 0.5f) * 2f;
        arrival.transform.localScale = Vector3.one * Mathf.SmoothStep(0.55f, 1.12f, pulse);
        Color glow = Color.Lerp(Color.white, PortalColor, pulse);
        glow.a = 1f - Mathf.SmoothStep(0f, 1f, pulse);
        arrival.startColor = arrival.endColor = glow;
    }

    private void SetLights(bool visible)
    {
        foreach (ParticleSystemRenderer light in lights)
            light.enabled = visible;
    }
}
