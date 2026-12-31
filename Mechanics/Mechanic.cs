using System.ComponentModel;
using Newtonsoft.Json.Converters;

namespace SimpleClickIt.Mechanics;

/// <summary>Strongboxes are left alone while they are locked. EssenceHelper can decide on essences.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum MechanicKind { Normal, Strongboxes, Essences }

[JsonConverter(typeof(StringEnumConverter))]
public enum ClickOn
{
    /// <summary>The label of the item or object.</summary>
    Label,

    /// <summary>One element inside the label, named by <see cref="MechanicEntry.LabelPart"/>.</summary>
    LabelPart,

    /// <summary>The object itself, for things that have no label.</summary>
    Object
}

/// <summary>Currency that the label of a strongbox, chest or essence can have a button for, in the order that they are used.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum LabelCurrency { Wisdom, Alchemy, Exalted, Vaal }

/// <summary>A group of things to click. Each one is a file in the mechanics folder.</summary>
public sealed class Mechanic
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }

    [DefaultValue(MechanicKind.Normal)]
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public MechanicKind Kind { get; set; }

    /// <summary>From how far away these are clicked, or null for the range in the settings.</summary>
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public int? ClickRange { get; set; }

    /// <summary>Place in the priority list, 0 is first.</summary>
    public int Priority { get; set; } = int.MaxValue;

    public List<MechanicEntry> Entries { get; set; } = [];
}

/// <summary>
/// One thing to click. Every condition that is set has to hold. <see cref="Paths"/> holds alternatives, of which one is enough.
/// </summary>
[JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
public sealed class MechanicEntry
{
    public const string DefaultSection = "Default";

    public string Name { get; set; } = "";
    public string? Description { get; set; }

    /// <summary>Heading that the entry is listed under, such as Act 1. Without one it is listed under <see cref="DefaultSection"/>.</summary>
    public string? Section { get; set; }

    public bool Enabled { get; set; } = true;

    /// <summary>Metadata path rules, see <see cref="PathRule"/>. For an item on the ground this is the path of the item.</summary>
    public List<string> Paths { get; set; } = [];

    /// <summary>An ItemFilterLibrary query. Only items can match it.</summary>
    public string? ItemFilter { get; set; }

    /// <summary>Name of an .ifl file in the filters folder. Only items can match it.</summary>
    public string? ItemFilterFile { get; set; }

    public string? LabelText { get; set; }

    /// <summary>Part of what the game calls the object, or of the base type of an item.</summary>
    public string? GameName { get; set; }

    /// <summary>An ExileCore2 EntityType, such as Chest.</summary>
    public string? EntityType { get; set; }

    /// <summary>Name of a component that the object must have, such as Shrine.</summary>
    public string? Component { get; set; }

    /// <summary>Normal, Magic, Rare or Unique.</summary>
    public List<string>? Rarity { get; set; }

    public int? MinAreaLevel { get; set; }
    public int? MaxAreaLevel { get; set; }

    [DefaultValue(ClickOn.Label)]
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public ClickOn ClickOn { get; set; }

    /// <summary>Child indexes that lead from the label to the element to click, such as "2,0".</summary>
    public string? LabelPart { get; set; }

    /// <summary>Leave it alone while its encounter still blocks it.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public bool OnlyWhenUnblocked { get; set; }

    /// <summary>Only used when no other entry of any mechanic matches.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public bool Fallback { get; set; }

    /// <summary>While this is in Don't Click, other entries do not click what it matches either, unless they use an item filter.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public bool BlockWhenOff { get; set; }

    /// <summary>What to use on it before it is opened. Null for nothing.</summary>
    public List<LabelCurrency>? UseCurrency { get; set; }

    /// <summary>Leaves it alone while the player has none of a currency that it needs. When off, it is opened without.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public bool LeaveWithoutCurrency { get; set; }

    /// <summary>How long the same one is left alone after the character used it.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public int LazyReclickSeconds { get; set; }

    /// <summary>Only clicked once the character is done with the last thing, and nothing else is clicked until it is done with this.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public bool WaitForInteraction { get; set; }

    /// <summary>Clicked even while monsters nearby pause clicking.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public bool BypassMonsters { get; set; }

    /// <summary>Clicked even while low life, energy shield or mana pauses clicking.</summary>
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.IgnoreAndPopulate)]
    public bool BypassVitals { get; set; }

    [JsonIgnore]
    public string SectionName => string.IsNullOrWhiteSpace(Section) ? DefaultSection : Section.Trim();

    [JsonIgnore]
    public bool HasItemFilter => !string.IsNullOrWhiteSpace(ItemFilter) || !string.IsNullOrWhiteSpace(ItemFilterFile);

    /// <summary>An entry without any condition would match everything, so it matches nothing instead.</summary>
    [JsonIgnore]
    public bool HasCondition => HasItemFilter || Paths.Any(path => !string.IsNullOrWhiteSpace(path))
        || !string.IsNullOrWhiteSpace(LabelText) || !string.IsNullOrWhiteSpace(EntityType) || !string.IsNullOrWhiteSpace(Component)
        || !string.IsNullOrWhiteSpace(GameName);
}

/// <summary>What is saved, exported and imported as one profile.</summary>
public sealed class MechanicProfile
{
    public string Name { get; set; } = "";
    public List<Mechanic> Mechanics { get; set; } = [];
}
