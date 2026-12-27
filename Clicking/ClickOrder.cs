namespace SimpleClickIt.Clicking;

/// <summary>Where something stands in the click order.</summary>
/// <param name="Priority">Place of its mechanic in the priority list.</param>
/// <param name="IgnoresDistance">Its mechanic goes by priority alone at this distance.</param>
/// <param name="Distance">From the player, in grid units.</param>
internal readonly record struct ClickRank(int Priority, bool IgnoresDistance, float Distance);

internal static class ClickOrder
{
    /// <summary>
    /// Mechanics that ignore distance come first, in priority order. The rest goes by distance, with a penalty
    /// for each place down the priority list. Where the mouse is does not matter here, only for where on the label to click.
    /// </summary>
    public static int Compare(ClickRank a, ClickRank b, int priorityPenalty)
    {
        if (a.IgnoresDistance != b.IgnoresDistance)
        {
            // Ignoring distance only helps against mechanics that are lower on the list.
            ClickRank first = a.IgnoresDistance ? a : b, other = a.IgnoresDistance ? b : a;
            if (first.Priority <= other.Priority)
                return a.IgnoresDistance ? -1 : 1;
        }
        else if (a.IgnoresDistance && a.Priority != b.Priority)
            return a.Priority.CompareTo(b.Priority);

        int byDistance = (a.Distance + a.Priority * (float)priorityPenalty).CompareTo(b.Distance + b.Priority * (float)priorityPenalty);
        if (byDistance != 0)
            return byDistance;
        int byPriority = a.Priority.CompareTo(b.Priority);
        return byPriority != 0 ? byPriority : a.Distance.CompareTo(b.Distance);
    }
}
