using System.Windows.Forms;
using ExileCore2.Shared.Nodes;
using Newtonsoft.Json;

namespace SimpleClickIt.Tests;

[TestClass]
public sealed class LazyPauseKeyTests
{
    [TestMethod]
    public void HoldingLeftAltPausesByDefault()
    {
        SimpleClickItSettings settings = new();
        settings.LazyModeHoldPauseKey.Value.Key.Should().Be(Keys.LMenu);
        HeldKey.IsModifier(settings.LazyModeHoldPauseKey.Value.Key).Should().BeTrue();
        settings.HasOneLazyPauseKey.Should().BeFalse();
    }

    [TestMethod]
    public void TheSameKeyTwiceIsNoticed()
    {
        SimpleClickItSettings settings = new() { LazyModeDisableKey = new HotkeyNodeV2(Keys.F3), LazyModeHoldPauseKey = new HotkeyNodeV2(Keys.F3) };
        settings.HasOneLazyPauseKey.Should().BeTrue();
    }

    [TestMethod]
    public void TheHoldKeySurvivesSaving()
    {
        string json = JsonConvert.SerializeObject(new HotkeyNodeV2(Keys.LMenu));
        JsonConvert.DeserializeObject<HotkeyNodeV2>(json)!.Value.Key.Should().Be(Keys.LMenu, json);
    }
}
