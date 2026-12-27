namespace SimpleClickIt.Tests;

[TestClass]
public sealed class PathRuleTests
{
    [DataTestMethod]
    [DataRow("Chests", "Metadata/Chests/Urn", true)]
    [DataRow("chests/urn", "Metadata/Chests/Urn", true)]
    [DataRow("Chests & Abyss", "Metadata/Chests/Abyss/Big", true)]
    [DataRow("Chests & Abyss", "Metadata/Chests/Urn", false)]
    [DataRow("Chests & !Abyss", "Metadata/Chests/Abyss/Big", false)]
    [DataRow("Chests & !Abyss", "Metadata/Chests/Urn", true)]
    [DataRow("Urn$", "Metadata/Chests/Urn", true)]
    [DataRow("Urn$", "Metadata/Chests/UrnBig", false)]
    [DataRow("Chests & !Urn$", "Metadata/Chests/Urn", false)]
    [DataRow("^Metadata/Chests/Conquerors/Supplies", "Metadata/Chests/Conquerors/SuppliesChestCampaign", true)]
    [DataRow("^metadata/chests", "Metadata/Chests/Urn", true)]
    [DataRow("^Chests", "Metadata/Chests/Urn", false)]
    [DataRow("^Metadata/Chests/Urn$", "Metadata/Chests/Urn", true)]
    [DataRow("^Metadata/Chests/Urn$", "Metadata/Chests/Urn/Urn", false)]
    [DataRow("Urn & !^Metadata/Chests", "Metadata/Chests/Urn", false)]
    [DataRow("Urn & !^Metadata/Chests", "Metadata/Other/Chests/Urn", true)]
    [DataRow("Items/Quest", "Metadata/Items/Quest/Key", true)]
    [DataRow("Items/Quest", "Metadata/OtherItems/Quest/Key", false)]
    [DataRow("Items/Quest", "Metadata/OtherItems/Quest/Items/Quest/Key", true)]
    [DataRow(" & Chests & ", "Metadata/Chests/Urn", true)]
    public void Matches(string line, string path, bool expected) => PathRule.Parse(line)!.Matches(path).Should().Be(expected);

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" & ")]
    [DataRow("!")]
    [DataRow("$")]
    [DataRow("^")]
    [DataRow("^$")]
    [DataRow("!Abyss")]
    public void LineWithNothingToLookForIsNotARule(string? line) => PathRule.Parse(line).Should().BeNull();
}
