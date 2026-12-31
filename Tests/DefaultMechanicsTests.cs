namespace SimpleClickIt.Tests;

[TestClass]
public sealed class DefaultMechanicsTests
{
    private static string? Match(Facts facts, Action<MechanicEntry>? change = null)
    {
        List<Mechanic> mechanics = DefaultMechanics.Create();
        if (change != null)
            mechanics.SelectMany(mechanic => mechanic.Entries).ToList().ForEach(change);
        MechanicMatch? match = new MechanicMatcher(mechanics, _ => [new Filter()]).Match(facts);
        return match == null ? null : $"{match.Mechanic.Id}/{match.Entry.Name}";
    }

    private static string? MatchAllOn(Facts facts) => Match(facts, entry => entry.Enabled = true);

    [DataTestMethod]
    [DataRow("Metadata/Items/Currency/CurrencyAddModToRare", "items/Currency")]
    [DataRow("Metadata/Items/Currency/CurrencyGreaterEssenceLife", "items/Essences")]
    [DataRow("Metadata/Items/Currency/DistilledEmotion1", "items/Liquid Emotions")]
    [DataRow("Metadata/Items/Currency/GoldCoin", null)]
    [DataRow("Metadata/Items/Maps/MapKeyTier5", "items/Waystones")]
    [DataRow("Metadata/Items/Expedition/Expedition2Logbook", "items/Expedition Logbooks")]
    [DataRow("Metadata/Items/Expedition/Expedition2LogbookMedved", "items/Omens")]
    [DataRow("Metadata/Items/SoulCores/RuneFire", "items/Runes")]
    [DataRow("Metadata/Items/Amulets/FourAmulet1", null)]
    [DataRow("Metadata/Items/Gems/SkillGemUncut", "items/Skill Gems")]
    public void Items(string path, string? expected) => Match(new Facts(path) { IsItem = true, EntityType = "WorldItem" }).Should().Be(expected);

    [DataTestMethod]
    [DataRow("Metadata/Items/Armours/Shields/FourShieldStrDex1", "items/Targes")]
    [DataRow("Metadata/Items/Armours/Shields/FourShieldDex1", "items/Bucklers")]
    [DataRow("Metadata/Items/Armours/Shields/FourShieldStrInt1", "items/Crest Shields")]
    [DataRow("Metadata/Items/Armours/Shields/FourShieldStr1", "items/Tower Shields")]
    [DataRow("Metadata/Items/Weapons/TwoHandWeapons/Staves/FourQuarterstaff1", "items/Quarterstaves")]
    [DataRow("Metadata/Items/Weapons/TwoHandWeapons/Staves/FourStaff1", "items/Staves")]
    [DataRow("Metadata/Items/Flasks/FourCharm1", "items/Charms")]
    public void EquipmentTypes(string path, string expected) => MatchAllOn(new Facts(path) { IsItem = true, EntityType = "WorldItem" }).Should().Be(expected);

    [TestMethod]
    public void UniqueEquipmentGoesByItsOwnEntry()
    {
        Facts ring = new("Metadata/Items/Rings/FourRing1") { IsItem = true, Rarity = "Unique" };
        Match(ring).Should().BeNull();
        MatchAllOn(ring).Should().Be("items/Unique Items");
        Match(ring, entry => entry.Enabled = entry.Name == "Rings").Should().BeNull();
        Facts tablet = new("Metadata/Items/TowerAugment/Tablet1") { IsItem = true, Rarity = "Unique" };
        Match(tablet, entry => entry.Enabled = entry.Name == "Other Unique Items").Should().Be("items/Other Unique Items");
        Match(tablet, entry => entry.Enabled = entry.Name == "Tablets").Should().Be("items/Tablets");
        Match(tablet, entry => entry.Enabled &= entry.Name is not ("Unique Items" or "Other Unique Items")).Should().Be("items/Tablets");
        Match(ring with { Rarity = "Rare" }, entry => entry.Enabled = entry.Name == "Rings").Should().Be("items/Rings");
    }

    [DataTestMethod]
    [DataRow("Metadata/Chests/StrongBoxes/ResearchStrongboxHigh", "Researcher's (currency)")]
    [DataRow("Metadata/Chests/Abyss/AbyssStrongboxCurrency", "Coffer (currency)")]
    [DataRow("Metadata/Chests/StrongBoxes/MartialStrongbox", "Blacksmith (weapons)")]
    [DataRow("Metadata/Chests/StrongBoxes/ResearchStrongboxExpedition", null)]
    public void StrongboxTypes(string path, string? expected)
    {
        string? match = MatchAllOn(new Facts(path) { EntityType = "Chest", Rarity = "Rare" });
        match.Should().Be(expected == null ? null : $"strongboxes/{expected}");
    }

    [TestMethod]
    public void EveryStrongboxCanBeTurnedOffWithoutAnotherEntryOpeningIt()
    {
        foreach (string path in new[] { "Metadata/Chests/StrongBoxes/ResearchStrongboxHigh", "Metadata/Chests/StrongBoxes/MartialStrongbox", "Metadata/Chests/Abyss/AbyssStrongboxCurrency" })
        {
            Facts box = new(path) { EntityType = "Chest", Rarity = "Rare" };
            List<Mechanic> mechanics = DefaultMechanics.Create();
            mechanics.Single(mechanic => mechanic.Id == "strongboxes").Entries.ForEach(entry => entry.Enabled = false);
            new MechanicMatcher(mechanics, _ => [new Filter()]).Match(box).Should().BeNull(path);
        }
    }

    [TestMethod]
    public void UniqueStrongboxesGoByTheirOwnEntry()
    {
        Facts box = new("Metadata/Chests/StrongBoxes/ResearchStrongbox") { EntityType = "Chest", Rarity = "Unique" };
        Match(box, entry => entry.Enabled = entry.Name == "Unique (varies)").Should().Be("strongboxes/Unique (varies)");
        Match(box, entry => entry.Enabled = entry.Name != "Unique (varies)").Should().BeNull();
        Match(box with { Path = "Metadata/Chests/StrongBoxes/LandmarkStrongbox/4_5_1LandmarkStrongbox" }).Should().Be("strongboxes/Act 4");
    }

    [DataTestMethod]
    [DataRow("Metadata/Chests/Ultimatum/UltimatumWaveRewardChest")]
    [DataRow("Metadata/Chests/Sanctum/SmallChest")]
    [DataRow("Metadata/Chests/Breach/BreachBoxChest")]
    [DataRow("Metadata/Chests/Conquerors/EndgameGoldChest")]
    public void ChestsOfRemovedMechanicsAreLeftAlone(string path) => MatchAllOn(new Facts(path) { EntityType = "Chest", Rarity = "Rare" }).Should().BeNull();

    [TestMethod]
    public void ABlockedExpeditionChestIsNotOpenedAsARareChest()
        => Match(new Facts("Metadata/Chests/LeaguesExpedition/ExpeditionChestCurrency2") { EntityType = "Chest", Rarity = "Rare", IsUnblocked = false }).Should().BeNull();

    [DataTestMethod]
    [DataRow("Metadata/Chests/Urn1", "Normal", null)]
    [DataRow("Metadata/Chests/Urn1", "Rare", "basic-chests/Rare Chests")]
    [DataRow("Metadata/Chests/MausoleumChestTrapped", "Normal", "basic-chests/Tomb of the Consort Chest")]
    [DataRow("Metadata/Chests/LeaguesExpedition/ExpeditionChestCurrency2", "Normal", "league-chests/Better Currency")]
    [DataRow("Metadata/Chests/LeaguesExpedition/Something", "Rare", "league-chests/Other")]
    [DataRow("Metadata/Chests/Abyss/AbyssDepthsChest", "Rare", "league-chests/Normal Depths")]
    [DataRow("Metadata/Chests/Abyss/AbyssDepthsChestFinal", "Rare", "league-chests/Final Depths")]
    [DataRow("Metadata/Chests/Conquerors/SuppliesChestCampaign", "Normal", "league-chests/Conqueror Chests")]
    [DataRow("Metadata/Chests/Conquerors/SmallChest", "Normal", "league-chests/Conqueror Chests")]
    public void Chests(string path, string rarity, string? expected) => Match(new Facts(path) { EntityType = "Chest", Rarity = rarity }).Should().Be(expected);

    [TestMethod]
    public void RocksAndRunesAreTwoEntries()
    {
        Match(new Facts("Metadata/StoneCircle/Objects/RuneRock1")).Should().Be("summoning-circles/Rocks");
        Match(new Facts("Metadata/StoneCircle/Objects/RuneRockReactivator")).Should().Be("summoning-circles/Runes");
    }

    [TestMethod]
    public void ShrinesAreFoundWithoutALabel()
    {
        Facts shrine = new("Metadata/Whatever") { HasLabel = false, Component = "Shrine" };
        Match(shrine).Should().Be("shrines/Shrines");
        Match(shrine with { IsUnblocked = false }).Should().BeNull();
    }

    [TestMethod]
    public void EveryEntryIsNamedAndCanMatch()
    {
        List<Mechanic> mechanics = DefaultMechanics.Create();
        mechanics.Select(mechanic => mechanic.Id).Should().OnlyHaveUniqueItems();
        foreach (Mechanic mechanic in mechanics)
        {
            mechanic.Entries.Should().NotBeEmpty();
            mechanic.Entries.Select(entry => (entry.Section, entry.Name)).Should().OnlyHaveUniqueItems();
            foreach (MechanicEntry entry in mechanic.Entries)
            {
                entry.Name.Should().NotBeNullOrWhiteSpace();
                entry.HasCondition.Should().BeTrue();
                entry.Paths.Should().NotContain(path => PathRule.Parse(path) == null, entry.Name);
            }
        }
    }

    /// <summary>The filter library looks through all loaded types, and those of ExileCore2 need MSBuild, which it finds the same way.</summary>
    [ClassInitialize]
    public static void FindMSBuild(TestContext _) => Microsoft.Build.Locator.MSBuildLocator.RegisterDefaults();

    [TestMethod]
    public void EveryItemFilterCompiles()
    {
        string[] queries = [.. DefaultMechanics.Create().SelectMany(mechanic => mechanic.Entries).Select(entry => entry.ItemFilter).OfType<string>()];
        queries.Should().NotBeEmpty();
        foreach (string query in queries)
            CompiledFilter.FromQuery(query).Error.Should().BeNull(query);
        CompiledFilter.FromQuery("NotAThing == 3").Error.Should().NotBeNullOrEmpty();
    }
}
