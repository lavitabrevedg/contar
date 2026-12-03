public enum TileType
{
    Empty,
    Start,
    Exit,
    Move,
    NumberObstacle,
    Wall,
    Womhole
}

public enum ExitCondition
{
    Free,
    OddOnly,
    EvenOnly,
    KeyRequired
}

[System.Serializable]
public struct SerializedTile
{
    public TileType type;
    public int value;
    public ExitCondition exitCondition;
    public bool hasKey;
}

[System.Serializable]
public class Wrapper<T>
{
    public T[] values;
}
