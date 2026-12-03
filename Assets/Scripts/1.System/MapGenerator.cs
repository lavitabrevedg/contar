using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;

public partial class MapGenerator : MonoBehaviour
{
    [Header("Map Settings")]
    public MapData mapData;
    [SerializeField] private CameraFitter cameraFitter;

    [Header("Tile Prefabs")]
    [SerializeField] private GameObject emptyPrefab;
    [SerializeField] private GameObject startPrefab;
    [SerializeField] private GameObject exitPrefab;
    [SerializeField] private GameObject movePrefab;
    [SerializeField] private GameObject numberObstaclePrefab;
    [SerializeField] private GameObject wallPrefab;
    [SerializeField] private GameObject womholePrefab;
    [SerializeField] private KeyFollower keyPrefab;
    [FormerlySerializedAs("PlayerPrefab")]
    [SerializeField] private GameObject playerPrefab;

    [Header("Grid Settings")]
    public float tileSize = 1f;
    [SerializeField] private float tileMoveDuration = 0.12f;

    [Header("Obstacle Break Effect")]
    [SerializeField] private float obstacleBreakDuration = 0.18f;
    [SerializeField] private float obstacleBreakScale = 1.16f;
    [SerializeField] private float obstacleBreakShakeStrength = 0.08f;
    [SerializeField] private float obstacleBreakFadeDelay = 0.04f;

    [Header("Hint Route")]
    [SerializeField] private float hintStepInterval = 0.18f;
    [SerializeField] private GameObject hintEffectPrefab;
    [SerializeField] private float hintEffectScale = 1f;
    [SerializeField] private int hintEffectSortingOrder = 15;

    [Header("Initial Map Reveal")]
    [SerializeField] private float tileRevealDuration = 0.18f;
    [SerializeField] private float playerRevealDuration = 0.18f;
    [SerializeField] private float totalRevealDuration = 0.8f;
    [SerializeField, Min(0.01f)] private float restartRevealDuration = 0.2f;
    [SerializeField] private Ease tileRevealEase = Ease.OutBack;

    private BaseTile[,] grid;
    private PuzzleMechanicLayout mechanicLayout;
    private PuzzleKeyState keyState;
    private KeyFollower keyFollower;
    private readonly Dictionary<Transform, Vector3> initialRevealScales = new Dictionary<Transform, Vector3>();
    private Transform generatedPlayerTransform;
    private Sequence initialRevealSequence;
    private AudioService audioService;


    private void OnDisable()
    {
        StopHintRoute();
        StopInitialReveal(true);
    }

    public void SetMapData(MapData nextMapData, bool regenerate)
    {
        if (nextMapData == null)
        {
            Debug.LogWarning("[MapGenerator] Cannot set an empty MapData.");
            return;
        }

        mapData = nextMapData;

        if (regenerate)
            GenerateMap();
    }

    public void GenerateMap()
    {
        ClearMap();

        if (mapData == null)
        {
            Debug.LogError("MapData가 없습니다.");
            return;
        }

        if (!PuzzleMechanics.TryGetLayout(mapData, out mechanicLayout, out string layoutError))
        {
            Debug.LogError($"[MapGenerator] {layoutError}", mapData);
            return;
        }

        if ((mechanicLayout.FirstWomhole.HasValue && womholePrefab == null)
            || (mechanicLayout.KeySpawn.HasValue && (keyPrefab == null || exitPrefab == null)))
        {
            Debug.LogError("[MapGenerator] Puzzle mechanic prefabs are missing.", this);
            return;
        }

        grid = new BaseTile[mapData.width, mapData.height];

        for (int y = 0; y < mapData.height; y++)
        {
            if (mapData.rows[y] == null || mapData.rows[y].values == null) continue;

            for (int x = 0; x < mapData.width; x++)
            {
                SerializedTile tileData = mapData.rows[y].values[x];
                CreateTile(x, y, tileData);
            }
        }

        keyState = mechanicLayout.CreateInitialKey();
        if (keyState.Phase == PuzzleKeyPhase.Waiting)
        {
            Vector2Int keyPosition = keyState.Position;
            keyFollower = Instantiate(keyPrefab, GridToWorld(keyPosition.x, keyPosition.y), Quaternion.identity, transform);
        }

        // 맵 생성 후 카메라와 배경을 맵 크기에 맞춰 조정
        if (cameraFitter != null)
            cameraFitter.Fit();
    }

    public void PlayInitialReveal(Action completed, bool isRestart = false)
    {
        StopInitialReveal(true);

        if (grid == null || mapData == null)
        {
            completed?.Invoke();
            return;
        }

        List<Transform> tileTransforms = GetTileTransformsInRevealOrder();
        if (tileTransforms.Count == 0)
        {
            completed?.Invoke();
            return;
        }

        PlayMapRevealSound();

        float startScale = isRestart ? 0.9f : 0f;
        for (int tileIndex = 0; tileIndex < tileTransforms.Count; tileIndex++)
            PrepareRevealTarget(tileTransforms[tileIndex], startScale);

        if (generatedPlayerTransform != null)
            PrepareRevealTarget(generatedPlayerTransform, startScale);

        initialRevealSequence = DOTween.Sequence();
        initialRevealSequence.SetUpdate(true);
        initialRevealSequence.SetTarget(transform);
        if (isRestart)
            initialRevealSequence.Append(DOVirtual.Float(startScale, 1f, Mathf.Max(0.01f, restartRevealDuration), SetRevealScale).SetEase(Ease.OutCubic));
        else
            AppendStaggeredReveal(tileTransforms);

        initialRevealSequence.OnComplete(() =>
        {
            initialRevealSequence = null;
            initialRevealScales.Clear();
            completed?.Invoke();
        });
    }

    private void SetRevealScale(float factor)
    {
        foreach (KeyValuePair<Transform, Vector3> target in initialRevealScales)
            target.Key.localScale = target.Value * factor;
    }

    private void AppendStaggeredReveal(List<Transform> tileTransforms)
    {
        float safeTileDuration = Mathf.Max(0.01f, tileRevealDuration);
        float safePlayerDuration = Mathf.Max(0.01f, playerRevealDuration);
        float safeTotalDuration = Mathf.Max(safeTileDuration + safePlayerDuration, totalRevealDuration);
        float tileStartWindow = Mathf.Max(0f, safeTotalDuration - safeTileDuration - safePlayerDuration);
        float tileInterval = tileTransforms.Count <= 1
            ? 0f
            : tileStartWindow / (tileTransforms.Count - 1);

        for (int tileIndex = 0; tileIndex < tileTransforms.Count; tileIndex++)
        {
            Transform tileTransform = tileTransforms[tileIndex];
            Vector3 targetScale = initialRevealScales[tileTransform];
            initialRevealSequence.Insert(
                tileIndex * tileInterval,
                tileTransform.DOScale(targetScale, safeTileDuration).SetEase(tileRevealEase));
        }

        float playerStartTime = tileStartWindow + safeTileDuration;
        if (generatedPlayerTransform != null && initialRevealScales.ContainsKey(generatedPlayerTransform))
        {
            Vector3 playerTargetScale = initialRevealScales[generatedPlayerTransform];
            initialRevealSequence.Insert(
                playerStartTime,
                generatedPlayerTransform.DOScale(playerTargetScale, safePlayerDuration).SetEase(tileRevealEase));
        }
        else
        {
            initialRevealSequence.AppendInterval(safePlayerDuration);
        }
    }

    public void StopInitialReveal(bool restoreScale)
    {
        if (initialRevealSequence != null)
        {
            initialRevealSequence.Kill(false);
            initialRevealSequence = null;
        }

        if (restoreScale)
        {
            foreach (KeyValuePair<Transform, Vector3> revealScale in initialRevealScales)
            {
                if (revealScale.Key != null)
                    revealScale.Key.localScale = revealScale.Value;
            }
        }

        initialRevealScales.Clear();
    }

    public void ClearMap()
    {
        StopInitialReveal(true);
        StopHintRoute();
        generatedPlayerTransform = null;
        mechanicLayout = default;
        keyState = default;
        keyFollower = null;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform childTransform = transform.GetChild(i);
            childTransform.gameObject.SetActive(false);
            childTransform.DOKill();

            BaseTile[] childTiles = childTransform.GetComponentsInChildren<BaseTile>(true);
            for (int tileIndex = 0; tileIndex < childTiles.Length; tileIndex++)
                childTiles[tileIndex].transform.DOKill();

            SpriteRenderer[] spriteRenderers = childTransform.GetComponentsInChildren<SpriteRenderer>(true);
            for (int rendererIndex = 0; rendererIndex < spriteRenderers.Length; rendererIndex++)
                spriteRenderers[rendererIndex].DOKill();

            TMP_Text[] labelTexts = childTransform.GetComponentsInChildren<TMP_Text>(true);
            for (int labelIndex = 0; labelIndex < labelTexts.Length; labelIndex++)
                labelTexts[labelIndex].DOKill();

            DestroyTileObject(childTransform.gameObject);
        }

        grid = null;
    }

    public Vector3 GridToWorld(int x, int y)
    {
        return new Vector3(x * tileSize , y * tileSize , 0f);
    }

    public Vector2Int ResolveWomhole(Vector2Int entry)
    {
        Vector2Int destination = mechanicLayout.ResolveWomhole(entry);
        if (destination != entry)
        {
            if (GetTile(entry.x, entry.y) is WomholeTile entryTile)
                entryTile.PlayTravelFeedback();

            if (GetTile(destination.x, destination.y) is WomholeTile destinationTile)
                destinationTile.PlayTravelFeedback(true);
        }

        return destination;
    }

    public void PlayWomholeTravel(PlayerController player, Vector2Int previousPlayerPosition,
        Vector2Int destination, Action completed)
    {
        if (keyState.Phase == PuzzleKeyPhase.Following && keyFollower != null)
            keyFollower.PlayWomholeDeparture();

        player.AnimateWomholeTo(destination, GridToWorld(destination.x, destination.y),
            () => TryMoveKey(previousPlayerPosition, destination, true, null), completed);
    }

    public bool TryMoveKey(Vector2Int previousPlayerPosition, Vector2Int playerPosition, bool usedWomhole,
        Action deliveryCompleted)
    {
        PuzzleKeyState nextKeyState = mechanicLayout.MoveKey(keyState, previousPlayerPosition, playerPosition, usedWomhole);
        if (nextKeyState.Equals(keyState))
            return false;

        bool positionChanged = nextKeyState.Position != keyState.Position;
        keyState = nextKeyState;
        if (!positionChanged && !usedWomhole)
            return false;

        Vector2Int keyPosition = nextKeyState.Position;
        Vector3 keyTarget = GridToWorld(keyPosition.x, keyPosition.y);
        if (nextKeyState.Phase != PuzzleKeyPhase.Delivered)
        {
            keyFollower.MoveTo(keyTarget, usedWomhole);
            return false;
        }

        KeyFollower deliveringKey = keyFollower;
        ExitTile keyExit = GetTile(keyPosition.x, keyPosition.y) as ExitTile;
        deliveringKey.MoveTo(keyTarget, false, () => deliveringKey.PlayDelivery(() =>
        {
            deliveringKey.gameObject.SetActive(false);
            if (keyExit != null)
            {
                keyExit.UnlockWithKey(deliveryCompleted);
                ResolveAudioService()?.PlayKeyExitUnlock();
            }
            else
            {
                deliveryCompleted?.Invoke();
            }
        }));
        return true;
    }

    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        int x = Mathf.RoundToInt(worldPos.x / tileSize);
        int y = Mathf.RoundToInt(worldPos.y / tileSize);
        return new Vector2Int(x, y);
    }

    public BaseTile GetTile(int x, int y)
    {
        if (grid == null || x < 0 || y < 0 || x >= mapData.width || y >= mapData.height)
            return null;
        return grid[x, y];
    }

    public bool TryGetExitTile(out ExitTile exitTile)
    {
        exitTile = null;
        if (grid == null)
            return false;

        for (int y = 0; y < grid.GetLength(1); y++)
        {
            for (int x = 0; x < grid.GetLength(0); x++)
            {
                ExitTile candidateExitTile = grid[x, y] as ExitTile;
                if (candidateExitTile == null)
                    continue;

                exitTile = candidateExitTile;
                return true;
            }
        }

        return false;
    }

    public void SwapTiles(Vector2Int a, Vector2Int b)
    {
        if (grid == null) return;

        BaseTile tileA = grid[a.x, a.y];
        BaseTile tileB = grid[b.x, b.y];

        grid[a.x, a.y] = tileB;
        grid[b.x, b.y] = tileA;

        MoveTileTransform(tileA, GridToWorld(b.x, b.y));
        MoveTileTransform(tileB, GridToWorld(a.x, a.y));
    }

    public bool ApplyObstaclePush(MoveResult result, Action obstacleBreakImpact, Action completed)
    {
        if (grid == null || result.pushedObstacle == null)
            return false;

        Vector2Int obstacleFrom = result.obstacleFrom;
        Vector2Int obstacleTarget = result.obstacleTarget;
        if (!IsInsideGrid(obstacleFrom) || !IsInsideGrid(obstacleTarget))
            return false;

        NumberObstacle obstacle = grid[obstacleFrom.x, obstacleFrom.y] as NumberObstacle;
        if (obstacle == null || obstacle != result.pushedObstacle)
            return false;

        Vector2Int pushDirection = obstacleTarget - obstacleFrom;
        Vector3 targetWorldPosition = GridToWorld(obstacleTarget.x, obstacleTarget.y);
        if (result.destroysPushedObstacle)
        {
            ReplaceGridPositionWithEmpty(obstacleFrom);
            obstacle.PlayPushFeedback(
                targetWorldPosition,
                pushDirection,
                true,
                obstacleBreakImpact,
                () => PlayObstacleBreakEffect(obstacle, completed));
            return true;
        }

        BaseTile targetTile = grid[obstacleTarget.x, obstacleTarget.y];
        if (!(targetTile is EmptyTile))
            return false;

        grid[obstacleFrom.x, obstacleFrom.y] = targetTile;
        grid[obstacleTarget.x, obstacleTarget.y] = obstacle;
        MoveTileTransform(targetTile, GridToWorld(obstacleFrom.x, obstacleFrom.y));
        obstacle.PlayPushFeedback(
            targetWorldPosition,
            pushDirection,
            false,
            null,
            completed);
        return true;
    }

    public void ReplaceTileWithEmpty(Vector2Int position)
    {
        if (grid == null) return;
        if (mapData == null) return;
        if (position.x < 0 || position.y < 0 || position.x >= mapData.width || position.y >= mapData.height)
            return;

        BaseTile previousTile = grid[position.x, position.y];
        if (previousTile != null)
        {
            previousTile.transform.DOKill();

            if (Application.isPlaying && previousTile is NumberObstacle)
                PlayObstacleBreakEffect(previousTile);
            else
                DestroyTileObject(previousTile.gameObject);
        }

        ReplaceGridPositionWithEmpty(position);
    }

    public bool TryCreatePuzzleSnapshot(
        Vector2Int playerPosition,
        int remainingMoves,
        out PuzzleSnapshot puzzleSnapshot)
    {
        puzzleSnapshot = null;
        if (mapData == null || grid == null)
            return false;

        List<Vector2Int> consumedMoveTiles = new List<Vector2Int>();
        List<PuzzleObstacleState> currentObstacles = new List<PuzzleObstacleState>();

        for (int y = 0; y < mapData.height; y++)
        {
            for (int x = 0; x < mapData.width; x++)
            {
                BaseTile tile = grid[x, y];
                MoveTile moveTile = tile as MoveTile;
                if (moveTile != null && moveTile.IsConsumed)
                    consumedMoveTiles.Add(new Vector2Int(x, y));

                NumberObstacle obstacle = tile as NumberObstacle;
                if (obstacle != null)
                {
                    currentObstacles.Add(new PuzzleObstacleState(
                        new Vector2Int(x, y),
                        obstacle.value));
                }
            }
        }

        string errorMessage;
        bool created = PuzzleSolver.TryCreateSnapshot(
            mapData,
            playerPosition,
            remainingMoves,
            consumedMoveTiles,
            currentObstacles,
            out puzzleSnapshot,
            out errorMessage,
            keyState);

        if (!created)
            Debug.LogWarning($"[MapGenerator] Could not create hint snapshot: {errorMessage}");

        return created;
    }

    private void PlayObstacleBreakEffect(BaseTile obstacleTile, Action completed = null)
    {
        if (obstacleTile == null)
            return;

        Transform obstacleTransform = obstacleTile.transform;
        Vector3 startScale = obstacleTransform.localScale;

        SpriteRenderer[] spriteRenderers = obstacleTile.GetComponentsInChildren<SpriteRenderer>(true);
        TMP_Text[] labelTexts = obstacleTile.GetComponentsInChildren<TMP_Text>(true);

        for (int rendererIndex = 0; rendererIndex < spriteRenderers.Length; rendererIndex++)
            spriteRenderers[rendererIndex].sortingOrder += 20;

        Sequence sequence = DOTween.Sequence();
        sequence.SetTarget(obstacleTransform);
        sequence.Join(obstacleTransform.DOShakePosition(obstacleBreakDuration, obstacleBreakShakeStrength, 14, 90f, false, true));
        sequence.Join(obstacleTransform.DOScale(startScale * obstacleBreakScale, obstacleBreakDuration * 0.45f).SetEase(Ease.OutBack));
        sequence.Append(obstacleTransform.DOScale(Vector3.zero, obstacleBreakDuration * 0.65f).SetEase(Ease.InBack));

        float fadeDuration = Mathf.Max(0.01f, obstacleBreakDuration - obstacleBreakFadeDelay);
        for (int rendererIndex = 0; rendererIndex < spriteRenderers.Length; rendererIndex++)
            sequence.Insert(obstacleBreakFadeDelay, spriteRenderers[rendererIndex].DOFade(0f, fadeDuration));

        for (int labelIndex = 0; labelIndex < labelTexts.Length; labelIndex++)
            sequence.Insert(obstacleBreakFadeDelay, labelTexts[labelIndex].DOFade(0f, fadeDuration));

        sequence.OnComplete(() =>
        {
            DestroyTileObject(obstacleTile.gameObject);
            completed?.Invoke();
        });
    }

    private void ReplaceGridPositionWithEmpty(Vector2Int position)
    {
        grid[position.x, position.y] = null;

        SerializedTile emptyTile = default;
        emptyTile.type = TileType.Empty;
        CreateTile(position.x, position.y, emptyTile);
    }

    private bool IsInsideGrid(Vector2Int position)
    {
        return grid != null
            && position.x >= 0
            && position.y >= 0
            && position.x < grid.GetLength(0)
            && position.y < grid.GetLength(1);
    }

    private void DestroyTileObject(GameObject tileObject)
    {
        if (tileObject == null)
            return;

        if (Application.isPlaying)
            Destroy(tileObject);
        else
            DestroyImmediate(tileObject);
    }

    private void MoveTileTransform(BaseTile tile, Vector3 targetPosition)
    {
        if (tile == null)
            return;

        tile.transform.DOKill();

        if (tile is NumberObstacle)
        {
            tile.transform.DOMove(targetPosition, tileMoveDuration).SetEase(Ease.OutQuad);
            return;
        }

        tile.transform.position = targetPosition;
    }

    private BaseTile CreateTile(int x, int y, SerializedTile tileData)
    {
        GameObject prefab = GetPrefab(tileData.type);
        if (prefab == null) return null;

        Vector3 pos = GridToWorld(x, y);
        GameObject go = Instantiate(prefab, pos, Quaternion.identity, transform);
        go.name = $"Tile_{x}_{y}_{tileData.type}";

        BaseTile tile = go.GetComponent<BaseTile>();
        tile.Init(tileData);
        grid[x, y] = tile;

        MoveTile moveTile = tile as MoveTile;
        if (moveTile != null)
            moveTile.SetAudioService(ResolveAudioService());

        if (tileData.type == TileType.Start)
        {
            CreatePlayer(x, y);
        }

        return tile;
    }

    private GameObject GetPrefab(TileType type)
    {
        switch (type)
        {
            case TileType.Empty: return emptyPrefab;
            case TileType.Start: return startPrefab;
            case TileType.Exit: return exitPrefab;
            case TileType.Move: return movePrefab;
            case TileType.NumberObstacle: return numberObstaclePrefab;
            case TileType.Wall: return wallPrefab;
            case TileType.Womhole: return womholePrefab;
            default: return null;
        }
    }

    private void CreatePlayer(int gridX, int gridY)
    {
        if (playerPrefab == null) return;
        if (GameManager.Instance == null) return;

        Vector3 spawnPos = GridToWorld(gridX, gridY);
        GameObject playerGO = Instantiate(playerPrefab, spawnPos, Quaternion.identity, transform);
        generatedPlayerTransform = playerGO.transform;

        PlayerController controller = playerGO.GetComponent<PlayerController>();
        if (controller == null) return;

        GameManager.Instance.RegisterPlayer(controller, new Vector2Int(gridX, gridY));
    }

    private List<Transform> GetTileTransformsInRevealOrder()
    {
        List<Transform> tileTransforms = new List<Transform>();

        for (int y = 0; y < mapData.height; y++)
        {
            for (int x = 0; x < mapData.width; x++)
            {
                BaseTile tile = grid[x, y];
                if (tile != null)
                    tileTransforms.Add(tile.transform);
            }
        }

        if (keyFollower != null)
            tileTransforms.Add(keyFollower.transform);

        return tileTransforms;
    }

    private void PrepareRevealTarget(Transform target, float startScale)
    {
        if (target == null)
            return;

        target.DOKill();
        initialRevealScales[target] = target.localScale;
        target.localScale *= startScale;
    }

    private void PlayMapRevealSound()
    {
        AudioService resolvedAudioService = ResolveAudioService();
        if (resolvedAudioService != null)
            resolvedAudioService.PlayMapReveal();
    }

    private AudioService ResolveAudioService()
    {
        if (audioService == null)
            audioService = FindFirstObjectByType<AudioService>();

        return audioService;
    }
}
