using System;
using DG.Tweening;
using UnityEngine;

public class ExitTile : BaseTile
{
    public ExitCondition condition;

    [SerializeField] private Sprite freeExitSprite;
    [SerializeField] private Sprite oddExitSprite;
    [SerializeField] private Sprite evenExitSprite;
    [SerializeField] private Sprite lockedExitSprite;
    [SerializeField, Min(0.01f)] private float unlockDuration = 0.3f;

    private Vector3 restingScale;
    private Sequence unlockSequence;

    public override void Init(SerializedTile data)
    {
        restingScale = transform.localScale;
        condition = data.exitCondition;
        if (condition == ExitCondition.KeyRequired)
            RevealConditionVisual();
        else
            ShowBaseVisual();

        SetTileLabel(condition == ExitCondition.KeyRequired && lockedExitSprite == null ? "KEY" : string.Empty);
    }

    public void ShowBaseVisual()
    {
        ApplySprite(freeExitSprite);
    }

    public void RevealConditionVisual()
    {
        ApplySprite(GetSpriteForCondition());
    }

    public override void OnPlayerEnter()
    {
        if (GameManager.Instance == null) return;

        int remainingMoves = GameManager.Instance.CurrentMoveCount;
        if (CanEnter(remainingMoves))
        {
            GameManager.Instance.NotifyStageCleared();
            return;
        }

        PlayBlockedFeedback();
        if (condition != ExitCondition.KeyRequired)
            ShowTileLabelFeedback(GetBlockedFeedbackText(), UnityEngine.Color.red);
        GameManager.Instance.NotifyExitBlocked(condition);
    }

    public void UnlockWithKey(Action completed = null)
    {
        if (condition != ExitCondition.KeyRequired)
        {
            completed?.Invoke();
            return;
        }

        unlockSequence?.Kill();
        transform.DOKill();
        transform.localScale = restingScale;
        unlockSequence = DOTween.Sequence();
        Vector3 compressedScale = new Vector3(restingScale.x * 0.15f, restingScale.y * 1.08f, restingScale.z);
        unlockSequence.Append(transform.DOScale(compressedScale, unlockDuration * 0.3f).SetEase(Ease.InQuad));
        unlockSequence.AppendCallback(() =>
        {
            condition = ExitCondition.Free;
            RevealConditionVisual();
            SetTileLabel(string.Empty);
        });
        unlockSequence.Append(transform.DOScale(restingScale, unlockDuration * 0.7f).SetEase(Ease.OutBack));
        unlockSequence.OnComplete(() =>
        {
            unlockSequence = null;
            completed?.Invoke();
        });
    }

    protected override void OnDisable()
    {
        unlockSequence?.Kill();
        unlockSequence = null;
        transform.localScale = restingScale;
        base.OnDisable();
    }

    private bool CanEnter(int moveCount)
    {
        switch (condition)
        {
            case ExitCondition.Free:
                return true;
            case ExitCondition.OddOnly:
                return moveCount % 2 != 0;
            case ExitCondition.EvenOnly:
                return moveCount % 2 == 0;
            default:
                return false;
        }
    }

    private string GetBlockedFeedbackText()
    {
        switch (condition)
        {
            case ExitCondition.OddOnly:
                return "Odd Moves";
            case ExitCondition.EvenOnly:
                return "Even Moves";
            default:
                return "Locked";
        }
    }

    private void ApplySprite(Sprite sprite)
    {
        SpriteRenderer tileSpriteRenderer = GetComponent<SpriteRenderer>();

        if (tileSpriteRenderer == null || sprite == null)
        {
            return;
        }

        tileSpriteRenderer.sprite = sprite;
    }

    private Sprite GetSpriteForCondition()
    {
        switch (condition)
        {
            case ExitCondition.Free:
                return freeExitSprite;
            case ExitCondition.OddOnly:
                return oddExitSprite;
            case ExitCondition.EvenOnly:
                return evenExitSprite;
            case ExitCondition.KeyRequired:
                return lockedExitSprite != null ? lockedExitSprite : freeExitSprite;
            default:
                return freeExitSprite;
        }
    }
}
