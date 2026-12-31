using ExileCore2;

namespace SimpleClickIt.Tests;

[TestClass]
public sealed class EssenceHelperBridgeTests
{
    private const long Id = 42;
    private static readonly LabelCurrency[] Both = [LabelCurrency.Exalted, LabelCurrency.Vaal];
    private static readonly Mechanic Essences = new() { Kind = MechanicKind.Essences };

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
    [DataRow("Exalt", LabelCurrency.Exalted)]
    [DataRow("Corrupt", LabelCurrency.Vaal)]
    public void OrbAdviceNamesTheOrbAndIsReportedWithTheClickDelay(string action, LabelCurrency orb)
    {
        EssenceHelperBridge bridge = Open();
        _answer = (action, "", 3);
        CurrencyStep step = bridge.Next(Id, Both);
        step.Should().Be(new CurrencyStep(CurrencyAction.Use, orb));
        bridge.Clicked(Id, orb);
        _reported.Should().Equal((Id, action, _settings.SameTargetWaitMs.Value, null, int.MaxValue));
        bridge.Next(Id, Both).Should().Be(step, "a noted click must not hold up the next advice");
    }

    [DataTestMethod]
    [DataRow("Exalt", LabelCurrency.Exalted)]
    [DataRow("Corrupt", LabelCurrency.Vaal)]
    public void AnOrbThatIsNotTickedIsLeftToThePlayer(string action, LabelCurrency orb)
    {
        EssenceHelperBridge bridge = Open();
        _answer = (action, "", 1);
        bridge.Next(Id, [orb]).Action.Should().Be(CurrencyAction.Use);
        bridge.Next(Id, [.. Both.Where(other => other != orb)]).Action.Should().Be(CurrencyAction.Wait);
        bridge.Next(Id, []).Action.Should().Be(CurrencyAction.Wait);
    }

    [DataTestMethod]
    [DataRow("Open", CurrencyAction.Open, null)]
    [DataRow("Wait", CurrencyAction.Wait, null)]
    [DataRow("NotSeen", CurrencyAction.Wait, null)]
    [DataRow("Leave", CurrencyAction.Leave, "why not")]
    [DataRow("SomethingNew", CurrencyAction.Leave, "unknown answer: 'SomethingNew' (why not)")]
    public void OnlyOpenOpensAndOnlyAnswersThatNeedThePlayerHaveAReason(string answer, object expected, string? reason)
    {
        _answer = (answer, "why not", null);
        CurrencyStep step = Open().Next(Id, []);
        step.Action.Should().Be((CurrencyAction)expected);
        if (reason == null)
            step.Reason.Should().BeNull();
        else
            step.Reason.Should().Contain(reason);
    }

    [TestMethod]
    public void ItOnlyDecidesOnEssencesAndOnlyWhileItIsOn()
    {
        EssenceHelperBridge bridge = Open();
        bridge.Advises(Essences).Should().BeTrue();
        bridge.Advises(new Mechanic { Kind = MechanicKind.Strongboxes }).Should().BeFalse();
        _settings.UseEssenceHelperBridge.Value = false;
        bridge.Advises(Essences).Should().BeFalse();
    }

    [DataTestMethod]
    [DataRow("InterfaceVersion")]
    [DataRow("GetAction")]
    [DataRow("OrbClicked")]
    [DataRow("version")]
    [DataRow("disabled")]
    public void WithoutAMatchingEssenceHelperEssencesAreLeftAloneAndTheBridgeStaysOn(string problem)
    {
        EssenceHelperBridge bridge = Open(problem, EssenceHelperBridge.InterfaceVersion + (problem == "version" ? 1 : 0));
        _running = problem != "disabled";
        _answer = ("Open", "", null);
        bridge.Next(Id, Both).Action.Should().Be(CurrencyAction.Leave);
        bridge.Next(Id, Both).Reason.Should().Contain("EssenceHelper");

        Update(bridge, 60_000);
        bridge.IsAvailable.Should().BeFalse();
        bridge.Advises(Essences).Should().BeTrue("the orbs that are ticked must not all be used instead");
        bridge.Next(Id, Both).Action.Should().Be(CurrencyAction.Leave);
    }

    [TestMethod]
    public void TheBridgeWorksAgainOnceEssenceHelperIsBack()
    {
        EssenceHelperBridge bridge = Open();
        _answer = ("Open", "", null);
        foreach (bool? running in new bool?[] { null, true, false, true })
        {
            _running = running;
            Update(bridge, 5_000);
            bridge.IsAvailable.Should().Be(running == true);
            bridge.Next(Id, Both).Action.Should().Be(running == true ? CurrencyAction.Open : CurrencyAction.Leave);
        }
    }

    [TestMethod]
    public void AClickThatIsNotNotedLeavesTheEssenceAloneForAWhile()
    {
        EssenceHelperBridge bridge = Open();
        _answer = ("Exalt", "", 1);
        _notesClicks = false;
        bridge.Clicked(Id, LabelCurrency.Exalted);
        bridge.Next(Id, Both).Action.Should().Be(CurrencyAction.Wait, "a second orb could be wasted");
        _now += _settings.RetryWaitMs.Value - 1;
        bridge.Next(Id, Both).Action.Should().Be(CurrencyAction.Wait);
        _now += 1;
        bridge.Next(Id, Both).Should().Be(new CurrencyStep(CurrencyAction.Use, LabelCurrency.Exalted));
    }

    [TestMethod]
    public void TheDefaultsOnlyUseOrbsWhenEssenceHelperSaysSo()
    {
        Mechanic essences = DefaultMechanics.Create().Single(mechanic => mechanic.Kind == MechanicKind.Essences);
        essences.Entries.Should().ContainSingle().Which.UseCurrency.Should().Equal(Both);
        EssenceHelperBridge bridge = new(_settings, () => _plugins, () => _running, () => _now);
        bridge.Advises(essences).Should().BeTrue();
        new SimpleClickItSettings().UseEssenceHelperBridge.Value.Should().BeTrue();

        EssenceHelperOptions options = new(_settings, bridge);
        options.TextsFor(essences).Should().NotBeNull();
        options.TextsFor(new Mechanic()).Should().BeNull();
        _settings.UseEssenceHelperBridge.Value = false;
        options.TextsFor(essences).Should().BeNull();
        EssenceHelperOptions.UsesVaalOrbs(essences).Should().BeTrue();
        options.Reset();
        bridge.Advises(essences).Should().BeTrue("the defaults come back with a Vaal Orb ticked");
        essences.Entries[0].Enabled = false;
        EssenceHelperOptions.UsesVaalOrbs(essences).Should().BeFalse();
    }
}
