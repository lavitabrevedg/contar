using System;
using UnityEngine;

public class NumberObstacle : BaseTile
{
    public int value;

    private NumberObstacleFeedback feedback;

    public override void Init(SerializedTile data)
    {
        value = data.value;
        SetTileLabel(value.ToString(), false);
    }

    public void PlayPushFeedback(
        Vector3 targetWorldPosition,
        Vector2Int direction,
        bool destroyOnImpact,
        Action impact,
        Action completed)
    {
        if (feedback == null)
            feedback = GetComponent<NumberObstacleFeedback>();

        if (feedback == null)
            feedback = gameObject.AddComponent<NumberObstacleFeedback>();

        feedback.PlayPush(targetWorldPosition, direction, destroyOnImpact, impact, completed);
    }
}
