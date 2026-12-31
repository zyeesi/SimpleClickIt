using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

/// <summary>What the editor says about the currency of an entry.</summary>
/// <param name="CanLeaveWithout">Whether the player can choose to leave it alone while a currency is missing.</param>
internal sealed record CurrencyTexts(string Title, string Tip, bool CanLeaveWithout, string LeaveTip);

/// <summary>Options that only some mechanics have, kept outside of the menu.</summary>
internal interface IMechanicOptions
{
    /// <summary>Draws them above the entries of an opened mechanic, if it has any.</summary>
    void Draw(Mechanic mechanic);

    /// <summary>What to say about its currency instead of the usual, or null.</summary>
    CurrencyTexts? TextsFor(Mechanic mechanic);

    /// <summary>Puts them back to how they were, together with the default mechanics.</summary>
    void Reset();
}
