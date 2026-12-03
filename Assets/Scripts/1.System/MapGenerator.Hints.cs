using System.Collections.Generic;
using UnityEngine;

public partial class MapGenerator
{
    private IReadOnlyList<PuzzleRouteStep> hintRoute;
    private Transform hintMarker;
    private HintArrowMotion hintMotion;
    private float hintStepStarted;
    private float hintStepDuration;

    public bool HasActiveHintRoute => hintRoute != null;
    public bool IsHintPreviewPlaying { get; private set; }
    public int HintIndex { get; private set; }
    public int HintCount => hintRoute == null ? 0 : hintRoute.Count;
    public PuzzleRouteStep CurrentHint => hintRoute[HintIndex];

    public void PlayHintRoute(IReadOnlyList<PuzzleRouteStep> route)
    {
        StartHintRoute(route, true);
    }

    public void GuideHintRoute(IReadOnlyList<PuzzleRouteStep> route)
    {
        StartHintRoute(route, false);
    }

    private void StartHintRoute(IReadOnlyList<PuzzleRouteStep> route, bool preview)
    {
        StopHintRoute();
        if (route == null || route.Count == 0)
            return;

        hintRoute = route;
        IsHintPreviewPlaying = preview;
        if (hintEffectPrefab != null)
        {
            hintMarker = Instantiate(hintEffectPrefab, transform).transform;
            hintMarker.localScale = Vector3.one * hintEffectScale;
            Vector2Int cell = CurrentHint.HighlightPosition;
            SpriteRenderer surface = GetTile(cell.x, cell.y).GetComponentInChildren<SpriteRenderer>();
            if (surface != null)
            {
                hintMotion = hintMarker.GetComponent<HintArrowMotion>();
                if (hintMotion != null)
                    hintMotion.Initialize(surface.sharedMaterial, hintEffectSortingOrder, tileSize);
            }
        }
        BeginHintStep();
    }

    private void BeginHintStep()
    {
        hintStepStarted = Time.unscaledTime;
        hintStepDuration = Mathf.Max(0.08f, hintStepInterval) * (CurrentHint.WarpDestination.HasValue ? 2f : 1f);
        Vector2Int entry = CurrentHint.HighlightPosition;
        Vector2Int destination = CurrentHint.WarpDestination ?? entry;
        hintMotion?.Begin(CurrentHint, GridToWorld(entry.x, entry.y), GridToWorld(destination.x, destination.y));
    }

    private void Update()
    {
        if (!HasActiveHintRoute)
            return;

        float elapsed = Time.unscaledTime - hintStepStarted;
        if (IsHintPreviewPlaying && elapsed >= hintStepDuration)
        {
            if (HintIndex + 1 == HintCount)
                SkipHintPreview();
            else
            {
                HintIndex++;
                BeginHintStep();
            }
            return;
        }

        if (!IsHintPreviewPlaying)
        {
            elapsed = Mathf.Repeat(elapsed, hintStepDuration + 0.55f);
            if (elapsed >= hintStepDuration)
                elapsed = 0f;
        }
        hintMotion?.Sample(elapsed / hintStepDuration);
    }

    public bool AdvanceHint(Vector2Int direction)
    {
        if (direction != CurrentHint.Direction || HintIndex + 1 >= HintCount)
            return false;

        HintIndex++;
        BeginHintStep();
        return true;
    }

    public void SkipHintPreview()
    {
        if (!IsHintPreviewPlaying)
            return;

        IsHintPreviewPlaying = false;
        HintIndex = 0;
        BeginHintStep();
    }

    public void StopHintRoute()
    {
        IsHintPreviewPlaying = false;
        hintRoute = null;
        HintIndex = 0;
        hintMotion = null;
        if (hintMarker != null)
        {
            hintMarker.gameObject.SetActive(false);
            DestroyTileObject(hintMarker.gameObject);
            hintMarker = null;
        }
    }
}
