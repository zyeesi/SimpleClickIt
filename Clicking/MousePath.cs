namespace SimpleClickIt.Clicking;

/// <summary>A shallow curve from one point to another that starts and stops smoothly.</summary>
internal readonly record struct MousePath(Vector2 Start, Vector2 FirstControl, Vector2 SecondControl, Vector2 End, int DurationMs)
{
    private const float ShortestCurved = 4f;
    private const float MostBend = 32f;

    /// <param name="pointerSpeed">The Windows pointer speed, 1 to 20, which sets the pace.</param>
    /// <param name="bend">How far and to which side it curves, -1 to 1.</param>
    public static MousePath Create(Vector2 start, Vector2 end, RectangleF window, int pointerSpeed, float bend)
    {
        Vector2 travel = end - start;
        float distance = travel.Length();
        if (distance < ShortestCurved)
            return new(start, start, end, end, 0);

        Vector2 curve = new Vector2(-travel.Y, travel.X) / distance * (MathF.Min(distance * 0.08f, MostBend) * bend);
        Vector2 min = window.TopLeft, max = window.BottomRight - Vector2.One;
        float speed = MathF.Sqrt(Math.Clamp(pointerSpeed, 1, 20) / 10f);
        int duration = (int)Math.Clamp((15f + 45f * MathF.Log2(1f + distance / 100f)) / speed, 12f, 220f);
        return new(start, Vector2.Clamp(start + travel / 3f + curve, min, max), Vector2.Clamp(end - travel / 3f + curve, min, max), end, duration);
    }

    public Vector2 At(double elapsedMs)
    {
        if (elapsedMs >= DurationMs)
            return End;
        if (elapsedMs <= 0)
            return Start;

        float time = (float)(elapsedMs / DurationMs);
        float progress = time * time * time * (10f + time * (-15f + 6f * time));
        Vector2 a = Vector2.Lerp(Start, FirstControl, progress);
        Vector2 b = Vector2.Lerp(FirstControl, SecondControl, progress);
        Vector2 c = Vector2.Lerp(SecondControl, End, progress);
        return Vector2.Lerp(Vector2.Lerp(a, b, progress), Vector2.Lerp(b, c, progress), progress);
    }
}
