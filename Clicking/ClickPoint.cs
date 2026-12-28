namespace SimpleClickIt.Clicking;

/// <summary>Picks where to click on a label: a spot that no other label covers and that is not under the game's own interface.</summary>
internal static class ClickPoint
{
    private const int Columns = 13;
    private const int Rows = 5;

    /// <summary>Labels react a little inside of their edge, so the outermost pixels are not used.</summary>
    private const float EdgeInset = 2f;

    /// <summary>With a mouse to stay close to, the random spot is one of this part of the free ones, the closest to where the mouse gets to the label.</summary>
    private const float NearShare = 0.25f;

    /// <param name="target">The label.</param>
    /// <param name="covers">Rectangles that may lie over it.</param>
    /// <param name="mouse">Where the mouse is, to click close to the nearest visible part of the label. Null to use the whole label when random and its centre when not.</param>
    /// <param name="random">Null to always return the best spot.</param>
    public static Vector2? Pick(RectangleF target, IReadOnlyList<RectangleF> covers, Vector2? mouse, Random? random, Func<Vector2, bool> isClickable)
    {
        float insetX = Math.Min(EdgeInset, target.Width / 4), insetY = Math.Min(EdgeInset, target.Height / 4);
        RectangleF area = new(target.X + insetX, target.Y + insetY, target.Width - 2 * insetX, target.Height - 2 * insetY);
        if (!(area.Width > 0 && area.Height > 0))
            return null;

        List<RectangleF> over = [.. covers.Where(cover => cover.Intersects(target))];
        bool IsFree(Vector2 point) => ClickPoint.IsFree(point, over, isClickable);

        Vector2 from = mouse ?? target.Center;
        Vector2 best = Vector2.Clamp(from, area.TopLeft, area.BottomRight);
        if (random == null && IsFree(best))
            return best;

        Vector2 cell = new(area.Width / Columns, area.Height / Rows);
        List<Vector2> free = [];
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                Vector2 point = area.TopLeft + cell * new Vector2(column + 0.5f, row + 0.5f);
                if (IsFree(point))
                    free.Add(point);
            }
        }

        if (free.Count == 0)
            return IsFree(best) ? best : null;
        // With its nearest part covered, the nearest visible one counts.
        if (!IsFree(best))
            best = free.MinBy(point => Vector2.DistanceSquared(point, from));
        if (random == null)
            return best;

        if (mouse != null)
        {
            free.Sort((a, b) => Vector2.DistanceSquared(a, best).CompareTo(Vector2.DistanceSquared(b, best)));
            int near = Math.Max(1, (int)MathF.Ceiling(free.Count * NearShare));
            free.RemoveRange(near, free.Count - near);
        }

        Vector2 picked = free[random.Next(free.Count)];
        Vector2 shifted = picked + cell * new Vector2(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
        return IsFree(shifted) ? shifted : picked;
    }

    public static bool IsFree(Vector2 point, IReadOnlyList<RectangleF> covers, Func<Vector2, bool> isClickable)
        => !covers.Any(cover => Holds(cover, point)) && isClickable(point);

    public static bool Holds(RectangleF rect, Vector2 point)
        => point.X >= rect.Left && point.X <= rect.Right && point.Y >= rect.Top && point.Y <= rect.Bottom;
}
