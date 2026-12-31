namespace SimpleClickIt.Clicking;

/// <summary>Leaves a target alone for a while when it cannot be clicked, so that it does not hold up the others. For labels, objects and orb buttons alike.</summary>
internal sealed class Retries(SimpleClickItSettings settings, Pacing pacing)
{
    private readonly Dictionary<uint, long> _waiting = [];
    private readonly Dictionary<uint, (int Count, long Last)> _clicks = [];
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

    /// <summary>How many times in a row the cursor did not get onto this target.</summary>
    public int MissesOf(uint id) => _misses.Id == id ? _misses.Count : 0;

    /// <summary>Call this for each click. Something that is still there after the last one, such as an item behind a wall, is left alone.</summary>
    public void Clicked(uint id, long now)
    {
        ForgetMisses();
        // What was not clicked for longer than giving up takes gets all tries again.
        int count = _clicks.TryGetValue(id, out var clicks) && now - clicks.Last < pacing.AfterClickMs + settings.RetryWaitMs.Value ? clicks.Count + 1 : 1;
        _clicks[id] = (count, now);
        if (count >= settings.RetriesBeforeGivingUp.Value)
            Wait(id, now);
    }

    /// <summary>Call this when the clicks did something, so that they no longer count.</summary>
    public void Worked(uint id)
    {
        _clicks.Remove(id);
        _waiting.Remove(id);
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
