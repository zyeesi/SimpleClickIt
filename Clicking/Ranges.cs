using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>
/// From how far away something is clicked, in grid units. The game ignores a click on something that is much further away than 24, but
/// currency was used from as far as 71 in the reach logs.
/// </summary>
internal sealed class Ranges(SimpleClickItSettings settings)
{
    /// <summary>For opening it or picking it up.</summary>
    public int Click(Mechanic mechanic) => mechanic.ClickRange ?? settings.ClickRange.Value;

    public int Currency => settings.CurrencyRange.Value;

    /// <summary>Nothing further away than this has to be looked at.</summary>
    public int Widest(IEnumerable<Mechanic> mechanics) => Math.Max(Currency, mechanics.Select(Click).DefaultIfEmpty(0).Max());

    /// <summary>Whether there is anything to do on it from this far away.</summary>
    /// <param name="hasLabel">False for items and for objects that are clicked themselves, which have no currency buttons.</param>
    public bool IsWorthwhile(MechanicMatch match, float distance, bool hasLabel)
        => distance <= Click(match.Mechanic) || hasLabel && distance <= Currency && MayTakeCurrency(match);

    private static bool MayTakeCurrency(MechanicMatch match) => match.Entry.UseCurrency is { Count: > 0 };
}
