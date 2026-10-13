using UnityEngine;

public class MoveTile : BaseTile
{
    private static readonly Color PositiveLabelColor = new Color(0.18f, 0.82f, 0.52f);
    private static readonly Color NegativeLabelColor = new Color(1f, 0.28f, 0.36f);

    public int value;

    private AudioService audioService;

    public bool IsConsumed { get; private set; }

    public override void Init(SerializedTile data)
    {
        value = data.value;
        IsConsumed = false;
        SetTileLabel(FormatValue(value), false);
        SetTileLabelColor(value >= 0 ? PositiveLabelColor : NegativeLabelColor);
    }

    public override void OnPlayerEnter()
    {
        if (IsConsumed) return;

        // value가 양수면 +타일, 음수면 -타일 역할
        if (GameManager.Instance == null) return;

        IsConsumed = true;
        GameManager.Instance.AddMoveCount(value);

        if (audioService != null)
            audioService.PlayMoveTile(value);

        ClearTileLabelAnimated();
    }

    public void SetAudioService(AudioService nextAudioService)
    {
        audioService = nextAudioService;
    }

    private string FormatValue(int moveValue)
    {
        if (moveValue > 0)
            return $"+{moveValue}";

        return moveValue.ToString();
    }
}
