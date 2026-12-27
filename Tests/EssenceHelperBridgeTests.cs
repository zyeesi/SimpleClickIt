using ExileCore2;

namespace SimpleClickIt.Tests;

[TestClass]
public sealed class EssenceHelperBridgeTests
{
    private const long Id = 42;

    private readonly PluginBridge _plugins = new();
    private readonly List<(long, string)> _reported = [];
    private (string, string) _answer = ("Wait", "");
    private long _now = 100_000;

    private EssenceHelperBridge Open(bool loaded = true, int version = EssenceHelperBridge.InterfaceVersion)
    {
        if (loaded)
        {
            _plugins.SaveMethod("EssenceHelper.InterfaceVersion", () => version);
            _plugins.SaveMethod("EssenceHelper.GetAction", (long id) => id == Id ? _answer : ("NotSeen", ""));
            _plugins.SaveMethod("EssenceHelper.OrbClicked", (long id, string action) => _reported.Add((id, action)));
        }
        return new EssenceHelperBridge(() => _plugins, () => _now);
    }

    [DataTestMethod]
    [DataRow("Exalt", "Exalted Orb", "/CurrencyAddModToRare.dds")]
    [DataRow("Corrupt", "Vaal Orb", "/CurrencyVaal.dds")]
    public void OrbAdviceNamesTheOrbAndIsReportedBack(string action, string orb, string icon)
    {
        EssenceHelperBridge bridge = Open();
        _answer = (action, "");
        EssenceStep step = bridge.Next(Id, out _)!.Value;
        EssenceHelperBridge.OrbFor(step).Should().Be((orb, icon));
        bridge.Clicked(Id, step);
        _reported.Should().Equal((Id, action));
    }

    [DataTestMethod]
    [DataRow("Open", "Open")]
    [DataRow("Wait", "Wait")]
    [DataRow("NotSeen", "NotSeen")]
    [DataRow("Leave", null)]
    [DataRow("SomethingNew", null)]
    public void OnlyOpenOpens(string action, string? expected)
    {
        _answer = (action, "reason");
        EssenceStep? step = Open().Next(Id, out _);
        step?.ToString().Should().Be(expected);
        if (step is { } known)
            EssenceHelperBridge.OrbFor(known).Should().BeNull();
    }

    [DataTestMethod]
    [DataRow(false, EssenceHelperBridge.InterfaceVersion)]
    [DataRow(true, EssenceHelperBridge.InterfaceVersion + 1)]
    public void WithoutAMatchingEssenceHelperEssencesAreLeftAlone(bool loaded, int version)
    {
        EssenceHelperBridge bridge = Open(loaded, version);
        _answer = ("Open", "");
        bridge.Next(Id, out _).Should().BeNull();
        bridge.Warning.Should().Contain("EssenceHelper");
    }

    [TestMethod]
    public void LeaveShowsItsReasonForAWhile()
    {
        EssenceHelperBridge bridge = Open();
        _answer = ("Leave", "needs a Vaal Orb");
        bridge.Next(Id, out _).Should().BeNull();
        bridge.Warning.Should().Contain("needs a Vaal Orb");
        _now += 3_000;
        bridge.Warning.Should().BeNull();
    }

    [TestMethod]
    public void AnEssenceThatCannotGoOnIsPassedOverThenTriedAgain()
    {
        EssenceHelperBridge bridge = Open();
        _answer = ("Exalt", "");
        for (int elapsed = 0; elapsed <= EssenceHelperBridge.MostHoldMs; elapsed += 100, _now += 100)
        {
            bridge.Next(Id, out _).Should().Be(EssenceStep.Exalt);
            bridge.Hold(Id, "button not found");
        }
        bridge.Next(Id, out _).Should().BeNull();
        bridge.Warning.Should().Contain("button not found");
        _now += EssenceHelperBridge.PassOverMs;
        bridge.Next(Id, out _).Should().Be(EssenceStep.Exalt);
    }
}
