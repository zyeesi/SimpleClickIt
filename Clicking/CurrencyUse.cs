using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

internal enum CurrencyAction
{
    /// <summary>Click the button of this currency.</summary>
    Use,

    /// <summary>Not now. Other things can be clicked in the meantime.</summary>
    Wait,

    /// <summary>Leave it to the player, for the reason that comes with it.</summary>
    Leave,

    /// <summary>There is nothing left to use on it.</summary>
    Open
}

internal readonly record struct CurrencyStep(CurrencyAction Action, LabelCurrency Currency = default, string? Reason = null);

/// <summary>What there is to know about the currencies for one strongbox, chest or essence. Only read when it is needed.</summary>
/// <param name="HasButton">The game only shows a button while that currency can be used and is in the inventory.</param>
/// <param name="IsNeeded">Whether it could be used if the player had any. False when that cannot be told.</param>
/// <param name="Count">How many are in the inventory, or null when it cannot be read.</param>
/// <param name="IsRuledOut">Whether it certainly cannot be used, so that there is no button to wait for. False when that cannot be told.</param>
internal sealed record CurrencyFacts(Func<LabelCurrency, bool> HasButton, Func<LabelCurrency, bool> IsNeeded, Func<LabelCurrency, int?> Count,
    Func<LabelCurrency, bool> IsRuledOut);

/// <summary>
/// Goes through the currencies that an entry is set to use, always in the order of <see cref="LabelCurrency"/>, before it is opened.
/// Each is used for as long as the game shows its button, which is how Exalted Orbs are used until no more fit.
/// </summary>
internal sealed class CurrencyUse(Pacing pacing)
{
    private sealed class State
    {
        public long? NothingLeftSince;
        public HashSet<LabelCurrency> Skipped { get; } = [];
    }

    private readonly Dictionary<uint, State> _states = [];

    // Only one at a time, because an orb that is gone from the inventory does not tell what it was used on.
    private (uint Id, LabelCurrency Currency, int? Count, long At)? _pending;

    public void Clear()
    {
        _states.Clear();
        _pending = null;
    }

    /// <param name="leaveWithout">Leave it alone when the player has none of what it needs, instead of going on without.</param>
    public CurrencyStep Next(uint id, IReadOnlyCollection<LabelCurrency> wanted, bool leaveWithout, CurrencyFacts facts, long now)
    {
        if (IsWaitingForEffect(facts, now))
            return new CurrencyStep(CurrencyAction.Wait);

        State state = StateOf(id);
        LabelCurrency[] left = [.. Enum.GetValues<LabelCurrency>()
            .Where(currency => wanted.Contains(currency) && !state.Skipped.Contains(currency) && !facts.IsRuledOut(currency))];
        bool canWaitForButton = false;
        foreach (LabelCurrency currency in left)
        {
            if (facts.HasButton(currency))
            {
                state.NothingLeftSince = null;
                return new CurrencyStep(CurrencyAction.Use, currency);
            }
            if (facts.Count(currency) != 0)
                canWaitForButton = true;
            else if (leaveWithout && facts.IsNeeded(currency))
            {
                state.NothingLeftSince = null;
                return new CurrencyStep(CurrencyAction.Leave, currency, $"no {LabelCurrencyInfo.Of(currency).Name} in the inventory");
            }
        }
        if (!canWaitForButton)
            return new CurrencyStep(CurrencyAction.Open);

        // Opening it cannot be taken back, so the buttons have to be gone for a moment.
        state.NothingLeftSince ??= now;
        return new CurrencyStep(now - state.NothingLeftSince < pacing.AfterClickMs ? CurrencyAction.Wait : CurrencyAction.Open);
    }

    /// <summary>Call this after a click on a currency button.</summary>
    /// <param name="count">How many were in the inventory before.</param>
    public void Clicked(uint id, LabelCurrency currency, int? count, long now) => _pending = (id, currency, count, now);

    /// <summary>Goes on without this currency for this one.</summary>
    public void Skip(uint id, LabelCurrency currency) => StateOf(id).Skipped.Add(currency);

    /// <summary>After a click, the game needs a moment to use the currency and to show the right buttons.</summary>
    private bool IsWaitingForEffect(CurrencyFacts facts, long now)
    {
        if (_pending is not { } click)
            return false;
        if (now - click.At < pacing.AfterClickMs)
            return true;
        // The others can only be used once.
        if (click.Currency != LabelCurrency.Exalted && facts.Count(click.Currency) < click.Count)
            StateOf(click.Id).Skipped.Add(click.Currency);
        _pending = null;
        return false;
    }

    private State StateOf(uint id) => _states.TryGetValue(id, out State? state) ? state : _states[id] = new State();
}

/// <summary>What the strongbox or chest itself tells about the currencies.</summary>
internal static class CurrencyRules
{
    public static bool IsUnidentified(string labelText) => labelText.Contains("Unidentified", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the currency certainly cannot be used. Modifiers have to be known before any are added.</summary>
    public static bool IsRuledOut(LabelCurrency currency, MonsterRarity? rarity, string labelText) => currency switch
    {
        LabelCurrency.Alchemy => rarity is MonsterRarity.Rare or MonsterRarity.Unique || IsUnidentified(labelText),
        LabelCurrency.Exalted => IsUnidentified(labelText),
        _ => false
    };
}

/// <summary>What the game calls the currencies.</summary>
/// <param name="Icon">The end of the texture on its button.</param>
/// <param name="Path">Of the item in the inventory.</param>
internal sealed record LabelCurrencyInfo(string Name, string Icon, string Path)
{
    private const string Root = "Metadata/Items/Currency/";

    public static LabelCurrencyInfo Of(LabelCurrency currency) => currency switch
    {
        LabelCurrency.Wisdom => new("Scroll of Wisdom", "/CurrencyIdentification.dds", Root + "CurrencyIdentification"),
        LabelCurrency.Alchemy => new("Orb of Alchemy", "/CurrencyUpgradeToRare.dds", Root + "CurrencyUpgradeToRare"),
        LabelCurrency.Exalted => new("Exalted Orb", "/CurrencyAddModToRare.dds", Root + "CurrencyAddModToRare"),
        LabelCurrency.Vaal => new("Vaal Orb", "/CurrencyVaal.dds", Root + "CurrencyCorrupt"),
        _ => throw new ArgumentOutOfRangeException(nameof(currency))
    };
}
