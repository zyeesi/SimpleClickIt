using ExileCore2;

namespace SimpleClickIt.Tests;

[TestClass]
public sealed class EssenceHelperBridgeTests
{
    private const long Id = 42;
    private const int ClickDelayMs = 140;

    private readonly PluginBridge _plugins = new();
    private readonly SimpleClickItSettings _settings = new();
    private readonly List<(long, string, int?, int?, int?)> _reported = [];
    private (string, string, double?) _answer = ("Wait", "", null);
    private bool _notesClicks = true;
    private bool? _running = true;
    private long _now = 100_000;

    private EssenceHelperBridge Open(string? missing = null, int version = EssenceHelperBridge.InterfaceVersion)
    {
        _settings.UseEssenceHelperBridge.Value = true;
        if (missing != "InterfaceVersion")
            _plugins.SaveMethod("EssenceHelper.InterfaceVersion", () => version);
        if (missing != "GetAction")
            _plugins.SaveMethod("EssenceHelper.GetAction", (long id) => id == Id ? _answer : ("NotSeen", "", null));
        if (missing != "OrbClicked")
            _plugins.SaveMethod("EssenceHelper.OrbClicked", (long id, string action, int? clickTimeout, int? giveUp, int? maxFailed) =>
            {
                _reported.Add((id, action, clickTimeout, giveUp, maxFailed));
                return _notesClicks;
            });
        return new EssenceHelperBridge(_settings, () => _plugins, () => _running, () => _now);
    }

    private void Update(EssenceHelperBridge bridge, int forMs)
    {
        for (long end = _now + forMs; _now < end; _now += 50)
            bridge.Update();
        bridge.Update();
    }

    [DataTestMethod]
    [DataRow("Exalt", "Exalted Orb", "/CurrencyAddModToRare.dds")]
    [DataRow("Corrupt", "Vaal Orb", "/CurrencyVaal.dds")]
    public void OrbAdviceNamesTheOrbAndIsReportedWithTheClickDelay(string action, string orb, string icon)
    {
        EssenceHelperBridge bridge = Open();
        _answer = (action, "", 3);
        EssenceStep step = bridge.Next(Id)!.Value;
        EssenceHelperBridge.OrbFor(step).Should().Be((orb, icon));
        bridge.Clicked(Id, step, ClickDelayMs);
        _reported.Should().Equal((Id, action, ClickDelayMs, null, null));
        bridge.Next(Id).Should().Be(step, "a noted click must not hold up the next advice");
    }

    [DataTestMethod]
    [DataRow("Open", true)]
    [DataRow("Wait", false)]
    [DataRow("NotSeen", false)]
    [DataRow("Leave", false)]
    [DataRow("SomethingNew", false)]
    public void OnlyOpenOpensAndTheRestHoldsNothingUp(string action, bool opens)
    {
        _answer = (action, "reason", null);
        Open().Next(Id).Should().Be(opens ? EssenceStep.Open : null);
        EssenceHelperBridge.OrbFor(EssenceStep.Open).Should().BeNull();
    }

    [TestMethod]
    public void OnlyAnswersThatNeedThePlayerAreShown()
    {
        EssenceHelperBridge bridge = Open();
        bridge.Next(Id);
        bridge.Warning.Should().BeNull();
        _answer = ("Dance", "why not", null);
        bridge.Next(Id);
        bridge.Warning.Should().Contain("unknown answer: 'Dance'").And.Contain("why not");
        _answer = ("Leave", "CORRUPT - no Vaal Orb", 5);
        bridge.Next(Id);
        bridge.Warning.Should().Contain("no Vaal Orb");
        _now += 3_000;
        bridge.Warning.Should().BeNull();
    }

    [DataTestMethod]
    [DataRow("InterfaceVersion")]
    [DataRow("GetAction")]
    [DataRow("OrbClicked")]
    [DataRow("version")]
    [DataRow("disabled")]
    public void WithoutAMatchingEssenceHelperEssencesAreLeftAloneThenTheBridgeTurnsOff(string problem)
    {
        EssenceHelperBridge bridge = Open(problem, EssenceHelperBridge.InterfaceVersion + (problem == "version" ? 1 : 0));
        _running = problem != "disabled";
        _answer = ("Open", "", null);
        bridge.Next(Id).Should().BeNull();
        bridge.Warning.Should().Contain("EssenceHelper");

        Update(bridge, EssenceHelperBridge.LostGraceMs - 500);
        _settings.UseEssenceHelperBridge.Value.Should().BeTrue("EssenceHelper may only be reloading");
        bridge.IsAvailable.Should().BeFalse();
        Update(bridge, 1_000);
        _settings.UseEssenceHelperBridge.Value.Should().BeFalse();
    }

    [TestMethod]
    public void TheBridgeStaysOnWhilePluginsLoadAndWhenEssenceHelperIsBackInTime()
    {
        EssenceHelperBridge bridge = Open();
        _running = null;
        Update(bridge, 30_000);
        foreach (bool running in new[] { false, true, false })
        {
            _running = running;
            Update(bridge, 2_000);
            bridge.IsAvailable.Should().Be(running);
        }
        _settings.UseEssenceHelperBridge.Value.Should().BeTrue("each time it is gone gets the full wait");
    }

    [DataTestMethod]
    [DataRow("Exalt")]
    [DataRow("Corrupt")]
    [DataRow("Open")]
    public void AnActionThatIsOffIsLeftToThePlayer(string action)
    {
        EssenceHelperBridge bridge = Open();
        _answer = (action, "", 1);
        EssenceStep step = bridge.Next(Id)!.Value;
        bridge.CanStillTake(Id, step).Should().BeTrue();
        (action switch { "Exalt" => _settings.EssenceHelperExalt, "Corrupt" => _settings.EssenceHelperCorrupt, _ => _settings.EssenceHelperRelease }).Value = false;
        bridge.CanStillTake(Id, step).Should().BeFalse("it can be turned off while the cursor is on its way");
        bridge.Next(Id).Should().BeNull();
        bridge.Warning.Should().BeNull();
    }

    [TestMethod]
    public void AdviceThatChangesBeforeTheClickIsNoLongerFollowed()
    {
        EssenceHelperBridge bridge = Open();
        _answer = ("Exalt", "", 1);
        bridge.CanStillTake(Id, EssenceStep.Exalt).Should().BeTrue();
        _answer = ("Wait", "", null);
        bridge.CanStillTake(Id, EssenceStep.Exalt).Should().BeFalse();
    }

    [TestMethod]
    public void AClickThatIsNotNotedLeavesTheEssenceAloneForAWhile()
    {
        EssenceHelperBridge bridge = Open();
        _answer = ("Exalt", "", 1);
        _notesClicks = false;
        bridge.Clicked(Id, EssenceStep.Exalt, ClickDelayMs);
        bridge.Next(Id).Should().BeNull("a second orb could be wasted");
        _now += EssenceHelperBridge.PassOverMs;
        bridge.Next(Id).Should().Be(EssenceStep.Exalt);
    }

    [TestMethod]
    public void AnEssenceThatCannotGoOnIsPassedOverThenTriedAgain()
    {
        EssenceHelperBridge bridge = Open();
        _answer = ("Exalt", "", 1);
        for (int elapsed = 0; elapsed <= EssenceHelperBridge.MostHoldMs; elapsed += 100, _now += 100)
        {
            bridge.Next(Id).Should().Be(EssenceStep.Exalt);
            bridge.Hold(Id, "button not found");
        }
        bridge.Next(Id).Should().BeNull();
        bridge.Warning.Should().Contain("button not found");
        _now += EssenceHelperBridge.PassOverMs;
        bridge.Next(Id).Should().Be(EssenceStep.Exalt);
    }

    [TestMethod]
    public void EssencesAreFoundWithTheirOwnEntryOffOnlyWhileTheBridgeIsOn()
    {
        List<Mechanic> mechanics = DefaultMechanics.Create();
        mechanics.Single(mechanic => mechanic.Kind == MechanicKind.Essences).Entries.ForEach(entry => entry.Enabled = false);
        Monolith monolith = new();
        new MechanicMatcher(mechanics, _ => []).Match(monolith).Should().BeNull();
        new MechanicMatcher(mechanics, _ => [], followsEssenceHelper: true).Match(monolith)!.Mechanic.Kind.Should().Be(MechanicKind.Essences);
    }

    private sealed class Monolith : IClickFacts
    {
        public string Path => "Metadata/MiscellaneousObjects/Monolith";
        public bool IsItem => false;
        public bool HasLabel => true;
        public string EntityType => "Monolith";
        public string GameName => "";
        public int AreaLevel => 80;
        public string? Rarity => null;
        public string? LabelText => null;
        public bool IsUnblocked => true;
        public bool HasComponent(string name) => false;
        public bool MatchesFilter(IItemFilter filter) => false;
    }
}
