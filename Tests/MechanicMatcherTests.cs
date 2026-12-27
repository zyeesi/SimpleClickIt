namespace SimpleClickIt.Tests;

internal sealed record Facts(string Path) : IClickFacts
{
    public bool IsItem { get; init; }
    public bool HasLabel { get; init; } = true;
    public string EntityType { get; init; } = "";
    public string GameName { get; init; } = "";
    public int AreaLevel { get; init; } = 65;
    public string? Rarity { get; init; } = "Normal";
    public string? LabelText { get; init; } = "";
    public bool IsUnblocked { get; init; } = true;
    public string Component { get; init; } = "";
    public bool PassesFilters { get; init; }

    public bool HasComponent(string name) => name == Component;
    public bool MatchesFilter(IItemFilter filter) => PassesFilters;
}

internal sealed record Filter(string? Error = null) : IItemFilter;

[TestClass]
public sealed class MechanicMatcherTests
{
    private static MechanicEntry Entry(string name, params string[] paths) => new() { Name = name, Paths = [.. paths] };

    private static Mechanic Group(int priority, params MechanicEntry[] entries) => new() { Id = $"m{priority}", Name = $"m{priority}", Priority = priority, Entries = [.. entries] };

    private static string? Match(Facts facts, params Mechanic[] mechanics) => Match(facts, null, mechanics);

    private static string? Match(Facts facts, string? filterError, params Mechanic[] mechanics)
        => new MechanicMatcher(mechanics, _ => [new Filter(filterError)]).Match(facts)?.Entry.Name;

    [TestMethod]
    public void TheMechanicHighestOnTheListWins()
        => Match(new Facts("a/b"), Group(2, Entry("low", "a")), Group(1, Entry("high", "b"))).Should().Be("high");

    [TestMethod]
    public void AnEntryThatIsOffOnlyBlocksOthersWhenItSaysSo()
    {
        MechanicEntry off = Entry("off", "a");
        off.Enabled = false;
        Match(new Facts("a/b"), Group(0, off), Group(1, Entry("on", "b"))).Should().Be("on");
        off.BlockWhenOff = true;
        Match(new Facts("a/b"), Group(0, off), Group(1, Entry("on", "b"))).Should().BeNull();
    }

    [TestMethod]
    public void ABlockedItemIsStillClickedForAnItemFilter()
    {
        MechanicEntry off = Entry("off", "a"), filter = new() { Name = "filter", ItemFilter = "x" };
        (off.Enabled, off.BlockWhenOff) = (false, true);
        Mechanic[] mechanics = [Group(0, off, Entry("on", "b")), Group(1, filter)];
        Match(new Facts("a/b") { IsItem = true, PassesFilters = true }, mechanics).Should().Be("filter");
        Match(new Facts("a/b") { IsItem = true }, mechanics).Should().BeNull();
    }

    [TestMethod]
    public void AFallbackOnlyGetsWhatNoOtherEntryNames()
    {
        MechanicEntry off = Entry("off", "a/b"), fallback = Entry("fallback", "a");
        off.Enabled = false;
        fallback.Fallback = true;
        Mechanic mechanic = Group(0, fallback, off);
        Match(new Facts("a/b"), mechanic).Should().BeNull();
        Match(new Facts("a/c"), mechanic).Should().Be("fallback");
        off.Enabled = true;
        Match(new Facts("a/b"), mechanic).Should().Be("off");
    }

    [TestMethod]
    public void AFallbackDoesNotGetWhatHasToWaitOrIsBlocked()
    {
        MechanicEntry waiting = Entry("waiting", "a"), fallback = Entry("fallback", "a");
        waiting.OnlyWhenUnblocked = true;
        fallback.Fallback = true;
        Match(new Facts("a") { IsUnblocked = false }, Group(0, waiting, fallback)).Should().BeNull();
        Match(new Facts("a"), Group(0, waiting, fallback)).Should().Be("waiting");

        MechanicEntry filter = new() { Name = "filter", ItemFilter = "x", Enabled = false, BlockWhenOff = true };
        Facts item = new("a") { IsItem = true, PassesFilters = true };
        Match(item, Group(0, filter, fallback)).Should().BeNull();
        filter.BlockWhenOff = false;
        Match(item, Group(0, filter, fallback)).Should().Be("fallback");
    }

    [TestMethod]
    public void AnUnreadableRarityMatchesNothing()
    {
        MechanicEntry rare = Entry("rare", "a");
        rare.Rarity = ["Rare"];
        Match(new Facts("a") { Rarity = "Rare" }, Group(0, rare)).Should().Be("rare");
        Match(new Facts("a") { Rarity = "Magic" }, Group(0, rare)).Should().BeNull();
        Match(new Facts("a") { Rarity = null }, Group(0, rare)).Should().BeNull();
    }

    [TestMethod]
    public void AnUnreadableRarityIsLeftAloneWhileItMightBeBlocked()
    {
        MechanicEntry unique = Entry("unique", "a");
        (unique.Rarity, unique.Enabled, unique.BlockWhenOff) = (["Unique"], false, true);
        Mechanic mechanic = Group(0, unique, Entry("all", "a"));
        Match(new Facts("a") { Rarity = null }, mechanic).Should().BeNull();
        Match(new Facts("a") { Rarity = "Rare" }, mechanic).Should().Be("all");
    }

    [DataTestMethod]
    [DataRow(null, "Default")]
    [DataRow(" ", "Default")]
    [DataRow(" Act 1 ", "Act 1")]
    public void AnEntryWithoutASectionIsListedUnderDefault(string? section, string expected) => new MechanicEntry { Section = section }.SectionName.Should().Be(expected);

    [TestMethod]
    public void EveryConditionHasToHold()
    {
        MechanicEntry entry = new()
        {
            Name = "entry", Paths = ["a"], EntityType = "Chest", Component = "Shrine", LabelText = "open", MinAreaLevel = 10, MaxAreaLevel = 20, GameName = "shrine", OnlyWhenUnblocked = true
        };
        Facts good = new("a") { EntityType = "Chest", Component = "Shrine", LabelText = "Please Open", GameName = "Old Shrine", AreaLevel = 10 };
        Match(good, Group(0, entry)).Should().Be("entry");
        foreach (Facts bad in new[]
                 {
                     good with { Path = "b" }, good with { EntityType = "Npc" }, good with { Component = "" }, good with { GameName = "Urn" }, good with { LabelText = "Close" },
                     good with { AreaLevel = 9 }, good with { AreaLevel = 21 }, good with { IsUnblocked = false }
                 })
            Match(bad, Group(0, entry)).Should().BeNull(bad.ToString());
    }

    [TestMethod]
    public void NothingFilledInOrOnlyExclusionsMatchesNothing()
    {
        Match(new Facts("a"), Group(0, new MechanicEntry { Name = "empty" })).Should().BeNull();
        Match(new Facts("a"), Group(0, Entry("exclusions", "!b"))).Should().BeNull();
        Match(new Facts("a"), Group(0, Entry("blank", " "))).Should().BeNull();
    }

    [TestMethod]
    public void AFilterThatDoesNotCompileOrIsNotForItemsMatchesNothing()
    {
        Mechanic mechanic = Group(0, new MechanicEntry { Name = "filter", ItemFilter = "x" });
        Match(new Facts("a") { IsItem = true, PassesFilters = true }, mechanic).Should().Be("filter");
        Match(new Facts("a") { IsItem = true, PassesFilters = true }, "broken", mechanic).Should().BeNull();
        Match(new Facts("a") { PassesFilters = true }, mechanic).Should().BeNull();
    }

    [TestMethod]
    public void ObjectsAndLabelsAreKeptApart()
    {
        MechanicEntry shrine = Entry("object", "a");
        shrine.ClickOn = ClickOn.Object;
        Mechanic mechanic = Group(0, shrine, Entry("label", "a"));
        Match(new Facts("a") { HasLabel = false }, mechanic).Should().Be("object");
        Match(new Facts("a"), mechanic).Should().Be("label");
        new MechanicMatcher([mechanic], _ => []).HasObjectRules.Should().BeTrue();
        shrine.Enabled = false;
        new MechanicMatcher([mechanic], _ => []).HasObjectRules.Should().BeFalse();
    }
}
