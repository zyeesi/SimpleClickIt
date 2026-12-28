namespace SimpleClickIt.Clicking;

/// <summary>Leaves a target alone for a while when it cannot be clicked, so that it does not hold up the others. For labels, objects and orb buttons alike.</summary>
internal sealed class Retries(SimpleClickItSettings settings)
{
    /// <summary>Something that is still there after being clicked for this long, such as an item behind a wall, is left alone too.</summary>
    public const int MostClickingMs = 5_000;

    /// <summary>Clicks further apart than this do not belong together.</summary>
    private const int ClickGapMs = 2_000;

    private readonly Dictionary<uint, long> _waiting = [];
    private readonly Dictionary<uint, (long First, long Last)> _clicks = [];
    private (uint Id, int Count) _misses;

    public void Clear()
    {
        _waiting.Clear();
        _clicks.Clear();
        ForgetMisses();
    }

    public bool IsWaiting(uint id, long now) => _waiting.TryGetValue(id, out long until) && now < until;

    /// <summary>Call this when the cursor did not get onto the target. Returns true when that was the last try for now.</summary>
    public bool Missed(uint id, long now)
    {
        _misses = (id, _misses.Id == id ? _misses.Count + 1 : 1);
        if (_misses.Count < settings.ClickTries.Value)
            return false;
        Wait(id, now);
        return true;
    }

    /// <summary>Call this for each click on something that should be gone after it.</summary>
    public void Clicked(uint id, long now)
    {
        ForgetMisses();
        long first = _clicks.TryGetValue(id, out var clicks) && now - clicks.Last < ClickGapMs ? clicks.First : now;
        _clicks[id] = (first, now);
        if (now - first >= MostClickingMs)
            Wait(id, now);
    }

    /// <summary>Only misses in a row count, so call this after any click.</summary>
    public void ForgetMisses() => _misses = default;

    private void Wait(uint id, long now)
    {
        ForgetMisses();
        _clicks.Remove(id);
        _waiting[id] = now + settings.RetryWaitMs.Value;
    }
}
