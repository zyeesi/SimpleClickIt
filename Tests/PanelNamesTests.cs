namespace SimpleClickIt.Tests;

[TestClass]
public sealed class PanelNamesTests
{
    [TestMethod]
    [DataRow("SellWindow", "Sell")]
    [DataRow("SellWindowHideout", "Sell")]
    [DataRow("CurrencyExchangePanel", "Currency exchange")]
    [DataRow("WorldMapElement", "World map")]
    [DataRow("Element", "Panel")]
    public void ATypeNameBecomesAReadableName(string typeName, string expected)
        => PanelNames.FromType(typeName).Should().Be(expected);

    [TestMethod]
    [DataRow("The Market", true)]
    [DataRow("Compétences", true)]
    [DataRow("Навыки", true)]
    [DataRow("\u5A58\u3F86\u7FF7", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    [DataRow("20", false)]
    public void OnlyReadableTextIsATitle(string? text, bool expected)
        => PanelNames.IsTitle(text).Should().Be(expected);
}
