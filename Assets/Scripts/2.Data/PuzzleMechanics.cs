using System;
using UnityEngine;

public enum PuzzleKeyPhase
{
    Absent,
    Waiting,
    Following,
    Delivered
}

public readonly struct PuzzleKeyState : IEquatable<PuzzleKeyState>
{
    public PuzzleKeyState(PuzzleKeyPhase phase, Vector2Int position)
    {
        Phase = phase;
        Position = position;
    }

    public PuzzleKeyPhase Phase { get; }
    public Vector2Int Position { get; }

    public bool Equals(PuzzleKeyState other)
    {
        return Phase == other.Phase && Position == other.Position;
    }

    public override bool Equals(object other)
    {
        return other is PuzzleKeyState otherState && Equals(otherState);
    }

    public override int GetHashCode()
    {
        return ((int)Phase * 397) ^ Position.GetHashCode();
    }
}

public readonly struct PuzzleMechanicLayout
{
    public PuzzleMechanicLayout(Vector2Int? firstWomhole, Vector2Int? secondWomhole,
        Vector2Int? keySpawn, Vector2Int? keyExit)
    {
        FirstWomhole = firstWomhole;
        SecondWomhole = secondWomhole;
        KeySpawn = keySpawn;
        KeyExit = keyExit;
    }

    public Vector2Int? FirstWomhole { get; }
    public Vector2Int? SecondWomhole { get; }
    public Vector2Int? KeySpawn { get; }
    public Vector2Int? KeyExit { get; }

    public PuzzleKeyState CreateInitialKey()
    {
        return KeySpawn.HasValue ? new PuzzleKeyState(PuzzleKeyPhase.Waiting, KeySpawn.Value) : default;
    }

    public Vector2Int ResolveWomhole(Vector2Int entry)
    {
        if (FirstWomhole == entry && SecondWomhole.HasValue)
            return SecondWomhole.Value;

        if (SecondWomhole == entry && FirstWomhole.HasValue)
            return FirstWomhole.Value;

        return entry;
    }

    public PuzzleKeyState MoveKey(PuzzleKeyState key, Vector2Int previousPlayerPosition,
        Vector2Int playerPosition, bool usedWomhole)
    {
        if (key.Phase == PuzzleKeyPhase.Waiting && key.Position == playerPosition)
            return new PuzzleKeyState(PuzzleKeyPhase.Following, playerPosition);

        if (key.Phase != PuzzleKeyPhase.Following)
            return key;

        Vector2Int distance = playerPosition - key.Position;
        if (!usedWomhole && Mathf.Abs(distance.x) <= 1 && Mathf.Abs(distance.y) <= 1)
            return key;

        Vector2Int nextPosition = usedWomhole ? playerPosition : previousPlayerPosition;
        PuzzleKeyPhase nextPhase = KeyExit == nextPosition ? PuzzleKeyPhase.Delivered : PuzzleKeyPhase.Following;
        return new PuzzleKeyState(nextPhase, nextPosition);
    }
}

public static class PuzzleMechanics
{
    public static int GetEntryMoveCost(bool entersWomhole)
    {
        return entersWomhole ? 0 : 1;
    }

    public static bool IsParityExit(ExitCondition condition)
    {
        return condition == ExitCondition.OddOnly || condition == ExitCondition.EvenOnly;
    }

    public static bool TryGetLayout(MapData map, out PuzzleMechanicLayout layout, out string error)
    {
        layout = default;
        if (map == null || map.width <= 0 || map.height <= 0 || map.rows == null || map.rows.Length != map.height)
        {
            error = "Map size and rows must match.";
            return false;
        }

        Vector2Int? firstWomhole = null;
        Vector2Int? secondWomhole = null;
        Vector2Int? keySpawn = null;
        Vector2Int? keyExit = null;

        for (int y = 0; y < map.height; y++)
        {
            Wrapper<SerializedTile> row = map.rows[y];
            if (row == null || row.values == null || row.values.Length != map.width)
            {
                error = $"Row {y} does not match the map width.";
                return false;
            }

            for (int x = 0; x < map.width; x++)
            {
                SerializedTile tile = row.values[x];
                Vector2Int position = new Vector2Int(x, y);
                if (tile.type == TileType.Womhole)
                {
                    if (!firstWomhole.HasValue)
                        firstWomhole = position;
                    else if (!secondWomhole.HasValue)
                        secondWomhole = position;
                    else
                    {
                        error = "A map can have zero or exactly two womhole tiles.";
                        return false;
                    }
                }

                if (tile.hasKey)
                {
                    if (tile.type != TileType.Empty || keySpawn.HasValue)
                    {
                        error = "Place at most one key, on an Empty tile.";
                        return false;
                    }

                    keySpawn = position;
                }

                if (tile.type == TileType.Exit && tile.exitCondition == ExitCondition.KeyRequired)
                {
                    if (keyExit.HasValue)
                    {
                        error = "A map can have at most one KeyRequired exit.";
                        return false;
                    }

                    keyExit = position;
                }
            }
        }

        if (firstWomhole.HasValue && !secondWomhole.HasValue)
        {
            error = "A map can have zero or exactly two womhole tiles.";
            return false;
        }

        if (keySpawn.HasValue != keyExit.HasValue)
        {
            error = "Place one key and one KeyRequired exit together.";
            return false;
        }

        layout = new PuzzleMechanicLayout(firstWomhole, secondWomhole, keySpawn, keyExit);
        error = string.Empty;
        return true;
    }
}
