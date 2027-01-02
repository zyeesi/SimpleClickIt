namespace SimpleClickIt.Clicking;

/// <summary>
/// Measures distances along the ground from a point on screen, in grid units. The camera looks down at an angle, so a circle on the
/// ground is an ellipse on screen, and it is larger at the bottom of the screen than at the top.
/// </summary>
/// <param name="Center">A point in the game window.</param>
/// <param name="StepX">How far one grid unit along the X axis of the world goes on screen, there.</param>
/// <param name="StepY">The same for the Y axis.</param>
internal readonly record struct GroundCircle(Vector2 Center, Vector2 StepX, Vector2 StepY)
{
    /// <summary>Distances are in grid units, while positions are in world units.</summary>
    public const float GridToWorld = 250f / 23f;

    /// <summary>Each round gets much closer to the spot on the ground. After four it is less than a hundredth of a pixel off.</summary>
    private const int Rounds = 4;

    /// <param name="near">Any position on the ground in view, such as that of the player. The ground is taken to be as high as that.</param>
    /// <param name="toScreen">From a position in the world to one in the game window.</param>
    /// <returns>Null when the camera cannot be read.</returns>
    public static GroundCircle? Around(Vector2 screen, Vector3 near, Func<Vector3, Vector2> toScreen)
    {
        GroundCircle circle = Measure(screen, near, toScreen);
        for (int i = 0; i < Rounds; i++)
        {
            Vector2 left = circle.ToGrid(screen - toScreen(near)) * GridToWorld;
            if (!float.IsFinite(left.X) || !float.IsFinite(left.Y))
                return null;
            near += new Vector3(left, 0);
            circle = Measure(screen, near, toScreen);
        }
        return float.IsFinite(circle.ToGrid(Vector2.One).LengthSquared()) ? circle : null;
    }

    /// <summary>How far the closest part of an area is from the center.</summary>
    public float DistanceTo(RectangleF area)
    {
        if (ClickPoint.Holds(area, Center))
            return 0;
        Vector2 a = ToGrid(area.TopLeft - Center), b = ToGrid(new Vector2(area.Right, area.Top) - Center);
        Vector2 c = ToGrid(area.BottomRight - Center), d = ToGrid(new Vector2(area.Left, area.Bottom) - Center);
        return MathF.Min(MathF.Min(ToLine(a, b), ToLine(b, c)), MathF.Min(ToLine(c, d), ToLine(d, a)));
    }

    /// <summary>The circle as a closed line on screen.</summary>
    public Vector2[] Outline(float radius, int segments)
    {
        Vector2[] points = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            (float sin, float cos) = MathF.SinCos(MathF.Tau * (i % segments) / segments);
            points[i] = Center + radius * (cos * StepX + sin * StepY);
        }
        return points;
    }

    private static GroundCircle Measure(Vector2 screen, Vector3 at, Func<Vector3, Vector2> toScreen)
    {
        Vector2 from = toScreen(at);
        return new(screen, toScreen(at + new Vector3(GridToWorld, 0, 0)) - from, toScreen(at + new Vector3(0, GridToWorld, 0)) - from);
    }

    private Vector2 ToGrid(Vector2 offset)
        => new Vector2(offset.X * StepY.Y - offset.Y * StepY.X, offset.Y * StepX.X - offset.X * StepX.Y) / (StepX.X * StepY.Y - StepX.Y * StepY.X);

    /// <summary>From zero to the closest point between two others.</summary>
    private static float ToLine(Vector2 a, Vector2 b)
    {
        Vector2 line = b - a;
        float length = line.LengthSquared();
        return (length > 0 ? a + line * Math.Clamp(-Vector2.Dot(a, line) / length, 0, 1) : a).Length();
    }
}
