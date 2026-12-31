namespace SimpleClickIt.Mechanics;

/// <summary>What the mechanics folder is filled with when there is none yet, and what Reset Defaults goes back to.</summary>
internal static class DefaultMechanics
{
    private const string Strongbox = "!strongbox";

    /// <summary>A new copy each time, in priority order.</summary>
    public static List<Mechanic> Create()
    {
        List<Mechanic> mechanics =
        [
            Shrines(), Doors(), Items(), Essences(), Strongboxes(), Expedition(), Miscellaneous(), CraftingRecipes(), LeagueChests(), BasicChests(),
            Levers(), VaalBeacon(), SummoningCircles()
        ];
        for (int i = 0; i < mechanics.Count; i++)
            mechanics[i].Priority = i;
        return mechanics;
    }

    private static Mechanic Shrines() => new()
    {
        Id = "shrines",
        Name = "Shrines",
        Entries =
        [
            new() { Name = "Shrines", Component = "Shrine", ClickOn = ClickOn.Object, OnlyWhenUnblocked = true },
            new() { Name = "Dark Shrines", Paths = ["DarkShrine"], ClickOn = ClickOn.Object, OnlyWhenUnblocked = true }
        ]
    };

    private static Mechanic Essences() => new()
    {
        Id = "essences",
        Name = "Essences",
        Kind = MechanicKind.Essences,
        // Meant for the EssenceHelper bridge, which is on by default and decides when to use them.
        Entries = [new() { Name = "Essence Monolith", Paths = ["MiscellaneousObjects/Monolith"], UseCurrency = [LabelCurrency.Exalted, LabelCurrency.Vaal] }]
    };

    private static Mechanic Expedition() => new()
    {
        Id = "expedition",
        Name = "Expedition",
        Entries =
        [
            new()
            {
                Name = "Remnants", Description = "Clicks the button on an Expedition Remnant.", Paths = ["Expedition2/Expedition2Encounter"],
                ClickOn = ClickOn.LabelPart, LabelPart = "2,0"
            }
        ]
    };

    private static Mechanic Miscellaneous() => new()
    {
        Id = "miscellaneous",
        Name = "Miscellaneous",
        Entries =
        [
            On("Stone Altar", null, "Maps/Augury/Objects/DoorLever"),
            On("Precursor Relay", "Gives an Atlas point.", "MiscellaneousObjects/AtlasPointDoodad"),
            On("Precursor Beacon", null, "Endgame/TowerCompletion"),
            On("Temporal Tether", null, "MiscellaneousObjects/Endgame/AnomalyObjectMaraketh$"),
            On("Draiocht Hengestone", null, "MiscellaneousObjects/Endgame/AnomalyObjectEzomyte$"),
            On("Runic Seal", null, "Objects/BossChainAnchor_"),
            On("Ballista", null, "PrisonerBossArenaBallista")
        ]
    };

    private static Mechanic CraftingRecipes() => new()
    {
        Id = "crafting-recipes", Name = "Crafting Recipes", Entries = [On("Crafting Recipes", null, "CraftingUnlocks")]
    };

    private static Mechanic VaalBeacon() => new()
    {
        Id = "vaal-beacon", Name = "Vaal Beacon", Entries = [On("Vaal Beacon", null, "LeagueIncursionNew/IncursionPedestalEncounter")]
    };

    private static Mechanic SummoningCircles() => new()
    {
        Id = "summoning-circles",
        Name = "Summoning Circles",
        Entries =
        [
            On("Rocks", "Click Summoning Circle rocks.", "StoneCircle/Objects/RuneRock & !RuneRockReactivator"),
            On("Runes", "Click runes that modify Summoning Circles, such as granting an additional use.", "StoneCircle/Objects/RuneRockReactivator")
        ]
    };

    private static Mechanic Doors() => new()
    {
        Id = "doors",
        Name = "Doors",
        Entries =
        [
            Off("Abyss Doors", null, "/Abyss/ & Door"),
            On("Doors", null, "Doors/BrutalistDoor & !/Abyss/", "Objects/DoorRandom & !/Abyss/", "Objects/ChapelDoor & !/Abyss/",
                "MiscellaneousObjects/Lights & !/Abyss/", "MiscellaneousObjects/Door & !/Abyss/")
        ]
    };

    private static Mechanic Levers()
    {
        MechanicEntry levers = Off("Levers", "Not tested, 10s wait is inherited", "Switch_Once", "FlowingMetal_StartButton", "VaalForgeMasterSluceLever",
            "4_5_2/Objects/PrisonBossDoorLever", "UniqueReactor_02/Objects/BossPlatformLever");
        levers.LazyReclickSeconds = 10;
        levers.WaitForInteraction = true;
        return new() { Id = "levers", Name = "Levers", Entries = [levers] };
    }

    private static Mechanic LeagueChests()
    {
        const string abyssOnly = $"!Final & {Strongbox}";
        List<MechanicEntry> entries =
        [
            .. Section("Expedition", unblocked: true,
                On("Better Currency", null, $"Expedition & Chest & Currency2 & {Strongbox}"),
                On("Currency", null, $"Expedition & Chest & Currency1 & {Strongbox}"),
                On("Unique", null, $"Expedition & Chest & Unique & {Strongbox}"),
                On("Generic", null, $"Expedition & Chest & Generic & {Strongbox}"),
                On("Other", null, [.. new[]
                    {
                        "Chests/LeaguesExpedition/", "Chests/LeagueExpedition/", "Chests/Expedition/", "Chests & Kalguuran & Crate",
                        "Expedition & Chest & LeagueFaction"
                    }.Select(path => $"{path} & !Currency1 & !Currency2 & !Unique & !Generic & {Strongbox}")])),
            .. Section("Abyss", unblocked: false,
                On("Final Depths", null, $"Abyss & Depths & Chest & Final & {Strongbox}"),
                On("Weapon", null, $"Abyss & Chest & Weapon & {abyssOnly}"),
                On("Armour", null, $"Abyss & Chest & Armour & {abyssOnly}"),
                On("Currency", null, $"Abyss & Chest & Currency & {abyssOnly}"),
                On("Jewellery", null, $"Abyss & Chest & Jewellery & {abyssOnly}"),
                On("Generic", null, $"Abyss & Chest & Generic & {abyssOnly}"),
                On("Normal Depths", null, $"Abyss/AbyssDepthsChest & !Weapon & !Armour & !Currency & !Jewellery & !Generic & {abyssOnly}")),
            .. Section("Vaal Beacon", unblocked: false, On("Vaal Beacon Chests", null, "LeagueIncursion/EncounterChest"))
        ];
        entries.ForEach(entry => entry.EntityType = nameof(EntityType.Chest));
        entries.AddRange(Section("Conqueror", unblocked: false, On("Conqueror Chests", null, "Chests/Conquerors/Supplies", "Chests/Conquerors/SmallChest")));
        return new() { Id = "league-chests", Name = "League Mechanic Chests", Entries = entries };

        static MechanicEntry[] Section(string name, bool unblocked, params MechanicEntry[] entries)
        {
            foreach (MechanicEntry entry in entries)
                (entry.Section, entry.OnlyWhenUnblocked) = (name, unblocked);
            return entries;
        }
    }

    private static Mechanic BasicChests()
    {
        List<MechanicEntry> entries =
        [
            .. Section("Act 1",
                On("Grelwood Runic Seal", null, "Objects/TreeOfSoulsNailStake"),
                On("Tomb of the Consort Chest", null, "Chests/MausoleumChestTrapped"),
                On("Cemetery of the Eternals Sarcophagus", "Always drops a random ring.", "1_7/Objects/Landmark_Chest"),
                On("Ogham Farmlands Lute Box", null, "QuestChests/Una/Lutebox"),
                On("Manor Ramparts Body", null, "1_14/Objects/HangingBody")),
            .. Section("Act 2",
                On("Mawdun Quarry Faridun War Cache", "Always gives an Artificer's Orb.", "Caravan/DreadnoughtMarakethChestQuarryLandmark"),
                On("Vastiri Outskirts Chest", null, "Chests/BurialChamberChestLandmark_02"),
                On("Traitor's Passage Bell Chest", null, "Chests/TraitorsPassageChestLandmark"),
                On("Titan Grotto Sword", "Drops a random rune.", "2_7/Objects/LandmarkSwordChest"),
                On("Impaled Corpse", null, "Chests/ImpaledGuardBodyLandmark"),
                Levels(1, 50, On("Effigy", "Drops a level 2 Uncut Support Gem.", "Chests/Effigy")),
                On("Keth Lower Chest", "Drops a level 7 spirit gem.", "Chest & Keth & LowerTemple"),
                On("Keth Chest", "Rare chest containing a magic amulet.", "Chest & Keth & Burial & !LowerTemple"),
                On("Deshar Unremembered", "Drops an Artificer's Orb.", "LandmarkSkeletonChest"),
                On("Deshar Corpse Chest", null, "CorpseChestCampsiteVastiriOutskirts"),
                On("Deshar Fallen Dekhara", "+2 passive points.", "Chests/SpireCorpseChest"),
                On("Spires of Deshar Sisters", null, "2_9_2/Objects/KinarhaActivator"),
                On("Path of Mourning Chests", "Four rare chests and a tier 2 support gem.", "2_9/Objects/TrappedChest")),
            .. Section("Act 3",
                On("Sandswept Marsh Basket", "Drops a Lesser Jeweller's Orb on the first run.", "CarverTribeWickerBasketLandmark02"),
                On("Jungle Ruins Chests", null, "PetrosphereChest"),
                On("Venom Crypts Sarcophagi", "Sarcophagi vary in rarity and loot; a rare sarcophagus can contain a level 3 Uncut Support Gem.",
                    "VaalSarcophagusLandmark"),
                On("Venom Crypts Vial", "Drops Corpse-snake Venom, a quest item to take to Servi.", "SnakeLadyPotionChest"),
                On("Chimeral Wetlands Chests", "Always drops a rare helmet or rare chestplate.", "Objects/Landmark_Chest & Act3"),
                On("Drowned City Barrels", "A rare chest and two rare monsters.", "Chests/BarrelSunkenCity"),
                On("Utzaal Idols", null, "3_14/Objects/GoldIdol"),
                On("Aggorat Idols", null, "3_16/Objects/GoldIdol6", "3_16/Objects/GoldIdol5", "3_16/Objects/GoldIdol4"),
                On("Utzaal Chests", "Rare and magic chests.", "Chests/VaalStoneChestNoDisable"),
                On("Set Ablaze", "Sets the effigy ablaze.", "Objects/BurningManEffigy")),
            .. Section("Act 4",
                On("Isle of Kin Fossil", "Always drops a Lesser Jeweller's Orb.", "4_1_1/Objects/Landmark_Chest"),
                On("Isle of Kin Flayed Sailer", "Required to complete the quest.", "IslandMap/IslandMapFragment01"),
                On("Isle of Kin Beast Pen", "Always gives a tier 4 support gem.", "4_1_1/Objects/BeastEncounterGate"),
                On("Isle of Kin Rhoa Pen", null, "4_1_1/Objects/RhoaEncounterGate"),
                On("Kedge Bay Dead Mans Chest", null, "IslandMap/IslandMapFragment02"),
                On("Journeys End Exploding Chests", null, "KedgeBayChests/ExplodingLandmarkChest"),
                On("Whakapanu Island Petrified Pirate", null, "IslandMap/IslandMapFragment03"),
                On("Shrike Island Corpse Nest", null, "IslandMap/IslandMapFragment04"),
                On("Shrike Island Impaled Karui", null, "ShrikeIsland/ImpaledKaruiCorpse"),
                Levels(53, 53, On("Heart of the Tribe Chest", null, "Chests/KaruiChest_04")),
                On("Singing Caverns Beckoning Clam", "Drops a quest item.", "4_3_2/Objects/SirenCaveShellChest"),
                On("Halls of the Dead Totem", "Allows you to choose between two permanent buffs.", "4_4_2/Objects/ArenaTotem"),
                On("Arastas Bells", "One bell drops 3 Exalted Orbs; the other drops 3 Regal Orbs.",
                    "4_8b/Objects/BellRegal", "4_8b/Objects/BellExalted"),
                On("Excavation Chest", null, "PrecursorFloorChests/PrecursorLandmarkChest_02"),
                On("Abandoned Prison Lever", null, "4_5_1/Objects/TortureLever", "4_5_1/Objects/PrisonLever"),
                On("Abandoned Prison Weapon Racks", null, "PrisonWeaponReack/ArmoryLandmarkWeaponRack")),
            .. Section("Act 5",
                On("Oriath Harbour Chest", null, "Oriath/FaustusBoatLandmark"),
                On("Plaza of Patrons Chest", null, "Chests/OriathPlazaChest"),
                On("Slums of Theopolis Chests", null, "5_2/Objects/LandmarkChest"),
                Levels(1, 59, On("Slums of Theopolis Crates", null, "Chests/CisternChestCrate06")),
                On("Cisterns Chest", null, "5_3_1/Objects/StolenArtLandmarkChest"),
                On("Hallowed Tombs", null, "5_8_1/Objects/AmbushLandmarkChest"),
                On("Gardens of Cecilia Maze Chests", null, "5_9/Objects/Maze_Chest"),
                On("Fallen Estates", null, "5_10/Objects/WineCellarLandmarkChest"),
                On("High Templar Gem Chest", null, "5_11/Objects/GemCraftingDevice"),
                On("High Templar Currency", null, "5_11/Objects/CurrencyDisplay"),
                On("Cradle of the Nine Chests", null, "5_13/Objects/OfficeChest", "5_13/Objects/LibraryScrollChest"),
                On("Procession Hall", null, "5_14/Objects/CurrencyReliquary"),
                On("Noble Terraces Bell", null, "5_15/Objects/BellChance", "5_15/Objects/BellAlchemy", "5_15/Objects/BellRegal"),
                On("Square of the Saviour", null, "5_16/Objects/LanddmarkChest", "5_16/Objects/LandmarkChest"),
                On("The Undercroft Chests", null, "5_12/Objects/LandmarkChest")),
            .. Section("Act 6",
                On("Lumerius Loot", null, "Four_Act5/LumeriusLootCache"),
                On("The Beast Loot", null, "Four_Act6/BeastLootCache")),
            .. Section("Other Basic Chests", Other("Normal", false), Other("Magic", false), Other("Rare", true))
        ];
        return new() { Id = "basic-chests", Name = "Basic & Campaign Chests", Entries = entries };

        static MechanicEntry[] Section(string name, params MechanicEntry[] entries)
        {
            foreach (MechanicEntry entry in entries)
                entry.Section = name;
            return entries;
        }

        static MechanicEntry Levels(int min, int max, MechanicEntry entry)
        {
            (entry.MinAreaLevel, entry.MaxAreaLevel) = (min, max);
            return entry;
        }

        static MechanicEntry Other(string rarity, bool enabled) => new()
        {
            Name = $"{rarity} Chests", Enabled = enabled, Paths = [$"/Chests/ & {Strongbox} & !Ultimatum & !Sanctum & !Breach & !Conquerors"], EntityType = nameof(EntityType.Chest),
            Rarity = [rarity], Fallback = true
        };
    }

    private static Mechanic Strongboxes()
    {
        const string other = "General", abyss = "Abyss", campaign = "Campaign";
        return new()
        {
            Id = "strongboxes",
            Name = "Strongboxes",
            Kind = MechanicKind.Strongboxes,
            Entries =
            [
                new()
                {
                    Name = "Unique (varies)", Enabled = false, Section = other, Paths = ["/StrongBoxes/ & !LandmarkStrongbox & !Expedition$", "AbyssStrongbox & !Expedition$"], Rarity = ["Unique"],
                    BlockWhenOff = true
                },
                Box("Regular (mixed loot)", other, true, "/StrongBoxes/ & Strongbox & Basic", "/StrongBoxes/Strongbox$", "/StrongBoxes/StrongboxLow$",
                    "/StrongBoxes/StrongboxHigh$", "/StrongBoxes/StrongboxHardMode$"),
                Box("Armourer (armour)", other, true, "/StrongBoxes/ & Armourer"),
                Box("Blacksmith (weapons)", other, true, "/StrongBoxes/ & Martial"),
                WithAlchemy(Box("Cartographer (waystones and tablets)", other, true, "/StrongBoxes/ & Cartographer & Strongbox")),
                Box("Jeweller (jewellery)", other, true, "/StrongBoxes/ & Jeweller & Strongbox"),
                Box("Large (+ quantity)", other, true, "/StrongBoxes/ & Large & Strongbox"),
                Box("Ornate (+ rarity)", other, true, "/StrongBoxes/ & Ornate & Strongbox"),
                Box("Arcane (caster weapons and foci)", other, true, "/StrongBoxes/ & Caster"),
                WithAlchemy(Box("Researcher's (currency)", other, true, "/StrongBoxes/ & Research")),
                Box("Solidified Corruption", other, false, "/StrongBoxes/ & Solidified & Corruption"),
                Box("Trove (mixed loot)", abyss, false, "Chests & Abyss & AbyssStrongboxGeneric"),
                Box("Coffer (currency)", abyss, false, "Chests & Abyss & AbyssStrongboxCurrency"),
                Box("Arsenal (weapons)", abyss, false, "Chests & Abyss & AbyssStrongboxWeapon"),
                Box("Armoury (armour)", abyss, false, "Chests & Abyss & AbyssStrongboxArmour"),
                Box("Cache (jewellery and jewels)", abyss, false, "Chests & Abyss & AbyssStrongboxJewellery"),
                Landmark("Act 4", true, "StrongBoxes/LandmarkStrongbox/4_5_1LandmarkStrongbox", "LandmarkStrongbox/4_5_2LandmarkStrongbox"),
                Landmark("Act 6", true, "StrongBoxes/LandmarkStrongbox/6_6_2LandmarkStrongbox1")
            ]
        };

        static MechanicEntry WithAlchemy(MechanicEntry box)
        {
            box.UseCurrency = [LabelCurrency.Alchemy];
            return box;
        }

        // Campaign strongboxes are always the same ones, so their rarity does not matter.
        static MechanicEntry Landmark(string name, bool enabled, params string[] paths)
        {
            MechanicEntry box = Box(name, campaign, enabled, paths);
            box.Rarity = null;
            return box;
        }

        // The strongboxes of an Expedition are part of the encounter and are never opened from here.
        static MechanicEntry Box(string name, string section, bool enabled, params string[] paths) => new()
        {
            Name = name, Section = section, Enabled = enabled, BlockWhenOff = true,
            Rarity = ["Normal", "Magic", "Rare"],
            Paths = [.. paths.Select(path => $"{path} & !Expedition$")]
        };
    }

    private static Mechanic Items()
    {
        const string other = "Other", augments = "Runes and Augments", keys = "Keys and Fragments", armour = "Armour", weapons = "Weapons";
        const string jewellery = "Jewellery and Accessories", salvage = "Salvageable Equipment";
        const string notUnique = "Rarity != ItemRarity.Unique";
        const string currency = "Items/Currency/";

        MechanicEntry unique = Off("Unique Items", "Unique equipment. While this is off, unique equipment is left alone even if its type is on.",
            "Items/Armours/", "Items/Weapons/", "Items/Amulets/", "Items/Belts/", "Items/Rings/", "Items/Quivers/", "Items/Flasks/", "Items/Jewels/");
        (unique.Section, unique.Rarity, unique.BlockWhenOff) = (other, ["Unique"], true);
        MechanicEntry otherUnique = On("Other Unique Items", "Uniques that are not equipment, such as waystones, tablets and relics.",
            "Items/ & !Items/Armours/ & !Items/Weapons/ & !Items/Amulets/ & !Items/Belts/ & !Items/Rings/ & !Items/Quivers/ & !Items/Flasks/ & !Items/Jewels/ & !Items/Quest");
        (otherUnique.Section, otherUnique.Rarity) = (other, ["Unique"]);
        MechanicEntry allCurrency = On("Currency", "All currency that has no entry of its own below.", currency);
        (allCurrency.Section, allCurrency.Fallback) = (other, true);

        return new()
        {
            Id = "items",
            Name = "Items",
            Entries =
            [
                allCurrency,
                unique,
                otherUnique,
                .. Section(other,
                    On("Quest Items", null, "Items/QuestItems", "Items/Quest/", $"{currency}CastawayExplosive"),
                    On("Waystones", null, "Items/Maps/MapKey"),
                    On("Tablets", null, "Items/TowerAugment/"),
                    On("Essences", null, $"{currency}CurrencyLesserEssence", $"{currency}CurrencyEssence", $"{currency}CurrencyGreaterEssence",
                        $"{currency}CurrencyPerfectEssence", $"{currency}CurrencyCorruptedEssence"),
                    On("Catalysts", null, $"{currency}CurrencyJewelleryQuality", $"{currency}CurrencyJewelQuality"),
                    On("Abyssal Bones", null, $"{currency}AbyssalBenchTicket"),
                    On("Expedition Materials", null, $"{currency}CurrencyVerisiumMetal", $"{currency}CurrencyVerisiumAlloy",
                        $"{currency}CurrencyArcaneFlux", $"{currency}CurrencyRerollRemnant"),
                    On("Expedition Logbooks", null, "/Items/Expedition/Expedition2Logbook$"),
                    On("Verisium Sentries", null, "Items/Sentinel/KalguurDrone"),
                    On("Liquid Emotions", null, $"{currency}DistilledEmotion"),
                    On("Omens", null, "Items/Omens/", $"{currency}Azmeri/VoodooOmens", $"{currency}AncestralOmen", $"{currency}Omen",
                        "Items/Expedition/Expedition2LogbookSpecial", "Items/Expedition/Expedition2LogbookMedved",
                        "Items/Expedition/Expedition2LogbookVorana", "Items/Expedition/Expedition2LogbookUhtred",
                        "Items/Expedition/Expedition2LogbookOlroth"),
                    On("Relics", null, "Items/Relics/"),
                    On("Skill Gems", null, "Items/Gems/", "Items/Gem/"),
                    Off("Gold", null, "Items/Gold/", $"{currency}GoldCoin")),
                .. Section("Wombgifts",
                    On("Lavish", null, "Items/Brequel/FruitCurrency"),
                    On("Ornate", null, "Items/Brequel/FruitAmulet"),
                    On("Banded", null, "Items/Brequel/FruitBelt"),
                    On("Signet", null, "Items/Brequel/FruitRing"),
                    On("Revelatory", null, "Items/Brequel/FruitBreachstone")),
                .. Section(augments,
                    On("Runes", null, "Items/SoulCores/Rune", "Items/SoulCores/Emergent"),
                    On("Soul Cores", null, "Items/SoulCores/SoulCore", "Items/SoulCores/Thesis"),
                    On("Idols", null, "Items/SoulCores/Idol", "Items/SoulCores/Talisman", "Items/SoulCores/Carved"),
                    On("Abyssal Eyes", null, "Items/SoulCores/AmanamusGaze", "Items/SoulCores/TecrodsGaze", "Items/SoulCores/KurgalsGaze",
                        "Items/SoulCores/UlamansGaze"),
                    On("Augment Shards", null, "Items/SoulCores/AugmentAnoint")),
                .. Section(keys,
                    On("Inscribed Ultimatums", null, "Items/UltimatumKey", "Items/Ultimatum/UltimatumKey", "Items/Ultimatum/ItemisedTrial"),
                    On("Trial Coins", null, "Items/Sanctum/SanctumKey", "Items/Sanctum/SanctumFloor"),
                    On("Trial Keys", null, "Items/Sanctum/SanctumBronzeKey", "Items/Sanctum/SanctumSilverKey", "Items/Sanctum/SanctumGoldKey"),
                    On("Endgame Fragments", null, "Items/MapFragments/CurrencyRitualBossFragment", "Items/MapFragments/CurrencyAfflictionFragment",
                        "Items/MapFragments/CurrencyWildwoodFragment", "Items/MapFragments/RitualFragment", "Items/Pinnacle/",
                        $"{currency}Ritual/RitualPinnacleKey", $"{currency}Breach/BreachPinnacleKey", $"{currency}Abyss/AbyssPinnacleKey",
                        $"{currency}Delirium/DeliriumPinnacleKey", $"{currency}Expedition/ExpeditionPinnacleKey", $"{currency}Atlas/VaalAtlasKey",
                        "Items/Ultimatum/TrialmasterKey"),
                    On("Breachstones", null, "Items/MapFragments/CurrencyBreachFragment"),
                    On("Vault Keys", null, "VaultKey & !/QuestItems/")),
                .. Section(armour,
                    Off("Helmets", null, "Items/Armours/Helmets/"),
                    Off("Body Armours", null, "Items/Armours/BodyArmours/"),
                    Off("Gloves", null, "Items/Armours/Gloves/"),
                    Off("Boots", null, "Items/Armours/Boots/"),
                    Off("Tower Shields", null, "Items/Armours/Shields/ & !FourShieldStrDex & !FourShieldDex & !FourShieldStrInt"),
                    Off("Targes", null, "Items/Armours/Shields/ & FourShieldStrDex"),
                    Off("Bucklers", null, "Items/Armours/Shields/ & FourShieldDex"),
                    Off("Crest Shields", null, "Items/Armours/Shields/ & FourShieldStrInt"),
                    Off("Foci", null, "Items/Armours/Focii/")),
                .. Section(weapons,
                    Off("One Hand Swords", null, "Items/Weapons/OneHandWeapons/OneHandSwords/"),
                    Off("One Hand Maces", null, "Items/Weapons/OneHandWeapons/OneHandMaces/"),
                    Off("Daggers", null, "Items/Weapons/OneHandWeapons/Daggers/"),
                    Off("Spears", null, "Items/Weapons/OneHandWeapons/OneHandSpears/"),
                    Off("Wands", null, "Items/Weapons/OneHandWeapons/Wands/"),
                    Off("Sceptres", null, "Items/Weapons/OneHandWeapons/Sceptres/"),
                    Off("Two Hand Swords", null, "Items/Weapons/TwoHandWeapons/TwoHandSwords/"),
                    Off("Two Hand Maces", null, "Items/Weapons/TwoHandWeapons/TwoHandMaces/"),
                    Off("Bows", null, "Items/Weapons/TwoHandWeapons/Bows/"),
                    Off("Crossbows", null, "Items/Weapons/TwoHandWeapons/Crossbows/"),
                    Off("Traps", null, "Items/Weapons/TwoHandWeapons/Traps/"),
                    Off("Talismans", null, "Items/Weapons/TwoHandWeapons/Talismans/"),
                    Off("Staves", null, "Items/Weapons & Staves/FourStaff"),
                    Off("Quarterstaves", null, "Items/Weapons & Staves/FourQuarterstaff")),
                .. Section(jewellery,
                    Off("Amulets", null, "Items/Amulets/"),
                    Off("Belts", null, "Items/Belts/"),
                    On("Rings", null, "Items/Rings/"),
                    Off("Quivers", null, "Items/Quivers/"),
                    On("Jewels", null, "Items/Jewels/"),
                    Off("Life Flasks", null, "Items/Flasks/FourFlaskLife"),
                    Off("Mana Flasks", null, "Items/Flasks/FourFlaskMana"),
                    Off("Charms", null, "Items/Flasks/FourCharm")),
                .. Salvage("Blacksmith's Whetstones", "Items/Weapons/ & !Wands/ & !FourStaff & !Sceptres/"),
                .. Salvage("Arcanist's Etchers", "Items/Weapons/ & Wands/", "Items/Weapons/ & FourStaff", "Items/Weapons/ & Sceptres/"),
                .. Salvage("Armourer's Scraps", "Items/Armours/"),
                .. Salvage("Glassblower's Baubles", "Items/Flasks/")
            ]
        };

        static MechanicEntry[] Section(string name, params MechanicEntry[] entries)
        {
            foreach (MechanicEntry entry in entries)
                entry.Section = name;
            return entries;
        }

        static MechanicEntry[] Salvage(string name, params string[] paths)
        {
            MechanicEntry one = Off($"{name}: 1", "Quality 1 to 9 percent.", paths);
            one.ItemFilter = $"ItemQuality >= 1 && ItemQuality <= 9 && {notUnique}";
            MechanicEntry more = Off($"{name}: 2+", "Quality of at least 10 percent.", paths);
            more.ItemFilter = $"ItemQuality >= 10 && {notUnique}";
            return Section(salvage, one, more);
        }
    }

    private static MechanicEntry On(string name, string? description, params string[] paths)
        => new() { Name = name, Description = description, Paths = [.. paths] };

    private static MechanicEntry Off(string name, string? description, params string[] paths)
        => new() { Name = name, Description = description, Paths = [.. paths], Enabled = false };
}
