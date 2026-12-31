namespace SimpleClickIt.Clicking;

/// <summary>How long to wait for the game, which depends on the connection to the server.</summary>
/// <param name="latency">In milliseconds, or null when it cannot be read.</param>
internal sealed class Pacing(SimpleClickItSettings settings, Func<int?> latency)
{
    /// <summary>The reach logs of 2026-12-30, at a latency of about 67 ms: 254 of 263 interactions and all 30 used orbs took less than 3 times that.</summary>
    private const int RoundTrips = 3;

    /// <summary>By when the game has reacted to nearly every click.</summary>
    public int ReactionMs => latency() is > 0 and var ms ? RoundTrips * ms : settings.SameTargetWaitMs.Value;

    /// <summary>The setting, or the time that the game needs if that is longer.</summary>
    public int AfterClickMs => Math.Max(settings.SameTargetWaitMs.Value, ReactionMs);
}
