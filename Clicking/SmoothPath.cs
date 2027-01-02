namespace SimpleClickIt.Clicking;

/// <summary>The shape and speed of one movement.</summary>
internal static class SmoothPath
{
    /// <summary>The shortest trips take this part of the time that is set.</summary>
    private const float ShortestShare = 0.5f;

    /// <summary>With an overshoot, the last part of the time is for the correction.</summary>
    private const float CorrectionShare = 0.25f;

    /// <summary>A longer trip takes longer, up to the time that is set.</summary>
    /// <param name="longTrip">From this distance on it takes the full time.</param>
    public static float Duration(float distance, float longTrip, int longestMs)
        => longestMs * Math.Clamp(MathF.Sqrt(distance / Math.Max(1f, longTrip)), ShortestShare, 1f);

    /// <summary>How much of the way is done. It starts and ends standing still.</summary>
    /// <param name="time">From 0 to 1.</param>
    /// <param name="overshoot">As a part of the distance.</param>
    public static float Progress(float time, float overshoot)
    {
        if (time >= 1)
            return 1;
        if (overshoot <= 0)
            return Ease(time);
        float turn = 1 - CorrectionShare;
        return time < turn ? Ease(time / turn) * (1 + overshoot) : 1 + overshoot * (1 - Ease((time - turn) / CorrectionShare));
    }

    /// <summary>A point on a cubic Bézier curve.</summary>
    /// <param name="bend">How far its control points are to the side, as a part of the distance. The sign is the side.</param>
    public static Vector2 At(Vector2 start, Vector2 end, float bend, float progress)
    {
        Vector2 travel = end - start, side = new Vector2(-travel.Y, travel.X) * bend;
        Vector2 first = start + travel / 3 + side, second = end - travel / 3 + side;
        float left = 1 - progress;
        return left * left * left * start + 3 * left * left * progress * first + 3 * left * progress * progress * second + progress * progress * progress * end;
    }

    /// <summary>The movement with the least jerk: it speeds up, and slows down again in the same way.</summary>
    private static float Ease(float time)
    {
        time = Math.Clamp(time, 0, 1);
        return time * time * time * (10 + time * (-15 + 6 * time));
    }
}
