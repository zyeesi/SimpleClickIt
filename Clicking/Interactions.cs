namespace SimpleClickIt.Clicking;

/// <summary>
/// Follows what the character is using. Most things can be clicked while it is still busy with the last one, but some have to wait.
/// </summary>
internal sealed class Interactions
{
    private sealed record Click(uint Id, bool BlocksOthers, long Until)
    {
        public bool HasStarted { get; set; }
    }

    // The game only shows after a moment that the character started with it.
    private Click? _click;

    /// <summary>What the character is using right now, or null.</summary>
    public uint? Current { get; private set; }

    /// <summary>Whether the character is using something, or may be about to because of the last click.</summary>
    public bool IsBusy => Current != null || _click != null;

    /// <summary>Whether nothing else may be clicked until the character is done with the last one.</summary>
    public bool BlocksEverything => _click?.BlocksOthers == true;

    public void Clear() => (_click, Current) = (null, null);

    /// <summary>Call this every frame, because using something only takes a moment.</summary>
    /// <param name="current">The Id of what the character is using, or null.</param>
    public void Update(uint? current, long now)
    {
        Current = current;
        if (_click is not { } click)
            return;
        if (current == click.Id)
            click.HasStarted = true;
        else if (click.HasStarted || now >= click.Until)
            _click = null;
    }

    /// <summary>Call this after a click that makes the character use something.</summary>
    /// <param name="reactionMs">By when the character should have started. After that, the click did nothing.</param>
    public void Clicked(uint id, bool blocksOthers, int reactionMs, long now) => _click = new Click(id, blocksOthers, now + reactionMs);
}
