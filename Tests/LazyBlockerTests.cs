namespace SimpleClickIt.Tests;

[TestClass]
public sealed class LazyBlockerTests
{
    [TestMethod]
    [DataRow("Lightning Arrow", true)]
    [DataRow("DodgeRollPlayer", true)]
    [DataRow("Move", false)]
    [DataRow("Interaction", false)]
    [DataRow("", false)]
    public void WalkingAndInteractingAreNotSkills(string name, bool isSkill) => LazyBlocker.IsPlayerSkill(name).Should().Be(isSkill);

    [TestMethod]
    public void AnEntryOnlyBypassesWhatItIsSetTo()
    {
        SoftPause both = new("Life is low", "2 Rare monsters"), monsters = new(null, "2 Rare monsters");
        MechanicEntry plain = new(), bypassMonsters = new() { BypassMonsters = true }, bypassVitals = new() { BypassVitals = true },
            bypassBoth = new() { BypassMonsters = true, BypassVitals = true };
        both.For(plain).Should().Be("Life is low");
        both.For(bypassMonsters).Should().Be("Life is low");
        both.For(bypassVitals).Should().Be("2 Rare monsters");
        both.For(bypassBoth).Should().BeNull();
        monsters.For(bypassMonsters).Should().BeNull();
        monsters.For(bypassVitals).Should().Be("2 Rare monsters");
    }

    [TestMethod]
    public void OnlyAnEntryThatIsOnMakesItLookDuringAPause()
    {
        MechanicEntry entry = new() { Name = "Shrine", Paths = ["Shrine"], BypassMonsters = true };
        Mechanic[] mechanics = [new() { Id = "a", Name = "A", Entries = [entry] }];
        new MechanicMatcher(mechanics, _ => []).HasBypass.Should().BeTrue();
        entry.Enabled = false;
        new MechanicMatcher(mechanics, _ => []).HasBypass.Should().BeFalse();
    }
}
