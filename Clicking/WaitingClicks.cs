namespace SimpleClickIt.Clicking;

/// <summary>
/// Clicks that the character has not started on yet. While it is busy the game only remembers the last click, so another one would
/// replace the one before it.
/// </summary>
internal sealed class WaitingClicks
{
    private readonly record struct Waiting(uint Id, long Until);

    // The oldest first.
    private readonly List<Waiting> _clicks = [];
    private uint? _current;

    public void Clear()
    {
        _clicks.Clear();
        _current = null;
    }

    /// <param name="patienceMs">How long the character may take to start on it. After that, the click did nothing.</param>
    public void Clicked(uint id, int patienceMs, long now)
    {
        _clicks.RemoveAll(click => click.Id == id);
        _clicks.Add(new Waiting(id, now + patienceMs));
    }

    /// <summary>Call this every frame.</summary>
    /// <param name="current">The Id of what the character is using, or null.</param>
    public void Update(uint? current, int patienceMs, long now)
    {
        if (current is { } id && current != _current)
        {
            // What was clicked before it does not get its turn any more, and what was clicked after it is next.
            _clicks.RemoveRange(0, _clicks.FindIndex(click => click.Id == id) + 1);
            for (int i = 0; i < _clicks.Count; i++)
                _clicks[i] = _clicks[i] with { Until = now + patienceMs };
        }
        _current = current;
    }

    /// <summary>Whether another click would replace one that still waits. While the character is free, it starts on one right away and a second can wait.</summary>
    public bool IsFull(long now) => _clicks.Count(click => now < click.Until) >= (_current == null ? 2 : 1);
}
