namespace SimpleClickIt.Tests;

[TestClass]
public sealed class LazyBlockerTests
{
    [TestMethod]
    [DataRow("Lightning Arrow", true)]
    [DataRow("Move", false)]
    [DataRow("Interaction", false)]
    [DataRow("", false)]
    public void WalkingAndInteractingAreNotSkills(string name, bool isSkill) => LazyBlocker.IsPlayerSkill(name).Should().Be(isSkill);
}
