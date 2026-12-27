namespace SimpleClickIt.Mechanics;

/// <summary>What the matcher needs to know about something that could be clicked. Null means it cannot be read right now.</summary>
internal interface IClickFacts
{
    /// <summary>Path of the item for an item on the ground, otherwise of the object.</summary>
    string Path { get; }
    bool IsItem { get; }
    bool HasLabel { get; }
    string EntityType { get; }

    /// <summary>What the game calls it, or empty.</summary>
    string GameName { get; }
    int AreaLevel { get; }
    string? Rarity { get; }
    string? LabelText { get; }

    /// <summary>Whether its encounter lets it be used: the blockage is gone, or without one it can be targeted.</summary>
    bool IsUnblocked { get; }

    bool HasComponent(string name);
    bool MatchesFilter(IItemFilter filter);
}

/// <summary>A compiled item filter.</summary>
internal interface IItemFilter
{
    string? Error { get; }
}

internal sealed record MechanicMatch(Mechanic Mechanic, MechanicEntry Entry);

/// <summary>Finds the entry that something on the ground belongs to.</summary>
internal sealed class MechanicMatcher
{
    private const int MostCachedPaths = 4096;

    private enum Outcome
    {
        No,

        /// <summary>It matches, but its encounter does not let it be used yet.</summary>
        NotYet,
        Unknown,
        Yes
    }

    private sealed record Rule(Mechanic Mechanic, MechanicEntry Entry, PathRule[] Paths, IItemFilter[] Filters, bool AlwaysOn)
    {
        public bool IsOn => AlwaysOn || Entry.Enabled;
    }

    private readonly Rule[] _rules;
    private readonly Dictionary<string, Rule[]> _rulesByPath = new(StringComparer.Ordinal);

    /// <summary>Whether any enabled entry is clicked on the object itself, which takes a scan of all entities to find.</summary>
    public bool HasObjectRules { get; }

    /// <param name="followsEssenceHelper">Its settings decide on essences, so every entry for them counts as enabled.</param>
    public MechanicMatcher(IEnumerable<Mechanic> mechanics, Func<MechanicEntry, IItemFilter[]> loadFilters, bool followsEssenceHelper = false)
    {
        // The path lines are parsed up front; a line that cannot match anything must not make the entry match everything.
        _rules = [.. from mechanic in mechanics.OrderBy(mechanic => mechanic.Priority)
                     from entry in mechanic.Entries
                     where entry.HasCondition
                     select new Rule(mechanic, entry, [.. entry.Paths.Select(PathRule.Parse).OfType<PathRule>()],
                         entry.HasItemFilter ? loadFilters(entry) : [], followsEssenceHelper && mechanic.Kind == MechanicKind.Essences)];
        HasObjectRules = _rules.Any(rule => rule.IsOn && rule.Entry.ClickOn == ClickOn.Object);
    }

    /// <summary>The enabled entry to click this for, or null when it should be left alone.</summary>
    public MechanicMatch? Match(IClickFacts facts)
    {
        Rule[] candidates = RulesFor(facts.Path);
        if (candidates.Length == 0)
            return null;

        MechanicMatch? match = Match(facts, candidates, fallback: false, out bool claimed);
        return match ?? (claimed ? null : Match(facts, candidates, fallback: true, out _));
    }

    private static MechanicMatch? Match(IClickFacts facts, Rule[] candidates, bool fallback, out bool claimed)
    {
        MechanicMatch? match = null;
        bool blocked = false;
        claimed = false;
        foreach (Rule rule in candidates)
        {
            MechanicEntry entry = rule.Entry;
            if (entry.Fallback != fallback)
                continue;
            Outcome outcome = Check(rule, facts);
            // Something that has to wait for its encounter must not be clicked by a fallback in the meantime.
            claimed |= outcome == Outcome.NotYet && !entry.HasItemFilter;
            if (outcome is Outcome.No or Outcome.NotYet || outcome == Outcome.Unknown && (rule.IsOn || !entry.BlockWhenOff))
                continue;
            if (!rule.IsOn)
            {
                blocked |= entry.BlockWhenOff;
                claimed |= entry.BlockWhenOff || !entry.HasItemFilter;
                continue;
            }

            claimed = true;
            // Candidates are in priority order, so the first match wins, except that a block only yields to an item filter.
            if (match == null || entry.HasItemFilter && !match.Entry.HasItemFilter)
                match = new MechanicMatch(rule.Mechanic, entry);
        }

        return blocked && match?.Entry.HasItemFilter != true ? null : match;
    }

    private static Outcome Check(Rule rule, IClickFacts facts)
    {
        MechanicEntry entry = rule.Entry;
        if (facts.HasLabel == (entry.ClickOn == ClickOn.Object)
            || !string.IsNullOrWhiteSpace(entry.EntityType) && !Same(entry.EntityType, facts.EntityType)
            || entry.MinAreaLevel is { } min && facts.AreaLevel < min
            || entry.MaxAreaLevel is { } max && facts.AreaLevel > max
            || !string.IsNullOrWhiteSpace(entry.Component) && !facts.HasComponent(entry.Component.Trim())
            || !string.IsNullOrWhiteSpace(entry.GameName) && !facts.GameName.Contains(entry.GameName.Trim(), StringComparison.OrdinalIgnoreCase))
            return Outcome.No;

        // Filters come last because they are the slowest to check.
        bool unknown = false;
        if (entry.Rarity is { Count: > 0 } rarities)
        {
            if (facts.Rarity is not { } rarity)
                unknown = true;
            else if (!rarities.Any(wanted => Same(wanted, rarity)))
                return Outcome.No;
        }

        if (!string.IsNullOrWhiteSpace(entry.LabelText))
        {
            if (facts.LabelText is not { } text)
                unknown = true;
            else if (!text.Contains(entry.LabelText.Trim(), StringComparison.OrdinalIgnoreCase))
                return Outcome.No;
        }

        if (entry.HasItemFilter && !(facts.IsItem && rule.Filters.Length > 0
                && rule.Filters.All(filter => filter.Error == null && facts.MatchesFilter(filter))))
            return Outcome.No;
        if (entry.OnlyWhenUnblocked && !facts.IsUnblocked)
            return Outcome.NotYet;
        return unknown ? Outcome.Unknown : Outcome.Yes;
    }

    private Rule[] RulesFor(string path)
    {
        if (_rulesByPath.TryGetValue(path, out Rule[]? rules))
            return rules;
        if (_rulesByPath.Count >= MostCachedPaths)
            _rulesByPath.Clear();
        return _rulesByPath[path] = [.. _rules.Where(rule => HasNoPaths(rule.Entry) || rule.Paths.Any(line => line.Matches(path)))];
    }

    private static bool HasNoPaths(MechanicEntry entry) => entry.Paths.All(string.IsNullOrWhiteSpace);

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b, StringComparison.OrdinalIgnoreCase);
}
