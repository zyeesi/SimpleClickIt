using ExileCore2.Shared.Attributes;
using ExileCore2.Shared.Interfaces;

namespace SimpleClickIt;

/// <summary>Everything that is not part of a mechanic. The mechanics have files of their own, see MechanicStore.</summary>
public sealed class SimpleClickItSettings : ISettings
{
    public ToggleNode Enable { get; set; } = new(false);

    // Many names start with LazyMode, from when there were other modes. They stay, because saved settings go by them.

    /// <summary>The game needs a moment to show what a click did, so the same thing is left alone for this long, or longer with a high latency, see Pacing.</summary>
    public RangeNode<int> SameTargetWaitMs { get; set; } = new(200, 80, 2000);

    /// <summary>After this many clicks on something that is still there, or on currency that is not used, it is left alone for RetryWaitMs.</summary>
    public RangeNode<int> RetriesBeforeGivingUp { get; set; } = new(5, 1, 20);

    /// <summary>Turns clicking off and on again.</summary>
    public HotkeyNodeV2 LazyModeDisableKey { get; set; } = new(Keys.F3);

    /// <summary>Pauses for as long as it is held.</summary>
    public HotkeyNodeV2 LazyModeHoldPauseKey { get; set; } = new(Keys.LMenu);

    /// <summary>With the same key for both, it only toggles.</summary>
    [JsonIgnore]
    public bool HasOneLazyPauseKey => LazyModeDisableKey.Value == LazyModeHoldPauseKey.Value;

    public ToggleNode RestoreCursorInLazyMode { get; set; } = new(true);

    /// <summary>How long the cursor stays on what it clicked, so that the game notices the click. Saved under its old name.</summary>
    [JsonProperty("LazyModeRestoreCursorDelayMs")]
    public RangeNode<int> StayAfterClickMs { get; set; } = new(20, 10, 40);

    /// <summary>With several things to click, the cursor is only put back after the last one.</summary>
    public ToggleNode GoStraightToNext { get; set; } = new(true);

    /// <summary>It could be set to less before, and a saved value is not kept within the slider by itself.</summary>
    internal void RaiseShortStay() => StayAfterClickMs.Value = Math.Max(StayAfterClickMs.Value, StayAfterClickMs.Min);


    // What pauses clicking. The menu lists these in two columns, together with BlockOnOpenPanels and VerifyCursorInGameWindowBeforeClick.
    public ToggleNode PauseWhileSprinting { get; set; } = new(true);
    public ToggleNode PauseInGracePeriod { get; set; } = new(true);
    public ToggleNode PauseNearLockedChests { get; set; } = new(true);
    public ToggleNode PauseNearMonsters { get; set; } = new(true);
    public ToggleNode PauseOnLowVitals { get; set; } = new(true);
    public ToggleNode DisableLazyModeLeftClickHeld { get; set; } = new(false);
    public ToggleNode DisableLazyModeRightClickHeld { get; set; } = new(false);
    public ToggleNode DisableLazyModeSkillInUse { get; set; } = new(true);
    public int LazyModeNormalMonsterBlockCount { get; set; }
    public int LazyModeNormalMonsterBlockDistance { get; set; } = 50;
    public ToggleNode LazyModeNormalMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeNormalMonsterColor { get; set; } = new(Color.White);
    public int LazyModeMagicMonsterBlockCount { get; set; }
    public int LazyModeMagicMonsterBlockDistance { get; set; } = 50;
    public ToggleNode LazyModeMagicMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeMagicMonsterColor { get; set; } = new(Color.FromArgb(255, 80, 130, 255));
    public int LazyModeRareMonsterBlockCount { get; set; }
    public int LazyModeRareMonsterBlockDistance { get; set; } = 50;
    public ToggleNode LazyModeRareMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeRareMonsterColor { get; set; } = new(Color.Yellow);
    public int LazyModeUniqueMonsterBlockCount { get; set; } = 1;
    public int LazyModeUniqueMonsterBlockDistance { get; set; } = 75;
    public ToggleNode LazyModeUniqueMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeUniqueMonsterColor { get; set; } = new(Color.Red);
    public RangeNode<int> LazyModeLifePercent { get; set; } = new(40, 0, 100);
    public RangeNode<int> LazyModeLifeFlat { get; set; } = new(0, 0, 100_000);
    public RangeNode<int> LazyModeEnergyShieldPercent { get; set; } = new(40, 0, 100);
    public RangeNode<int> LazyModeEnergyShieldFlat { get; set; } = new(0, 0, 100_000);
    public RangeNode<int> LazyModeManaPercent { get; set; } = new(0, 0, 100);
    public RangeNode<int> LazyModeManaFlat { get; set; } = new(0, 0, 100_000);

    public ToggleNode BlockOnOpenPanels { get; set; } = new(true);
    public ToggleNode RandomiseClickPosition { get; set; } = new(true);

    /// <summary>Clicks the part of a label that is closest to the mouse. Saved under its old name.</summary>
    [JsonProperty("ClickNearMouse")]
    public ToggleNode ClickNearestPart { get; set; } = new(true);

    /// <summary>Only clicks what is within NearMouseRadius.</summary>
    public ToggleNode OnlyNearMouse { get; set; } = new(false);

    /// <summary>From the mouse, in grid units along the ground, like ClickRange.</summary>
    public RangeNode<int> NearMouseRadius { get; set; } = new(15, 1, 100);
    public ToggleNode ShowMouseRadius { get; set; } = new(false);

    // From the character, in grid units. The menu calls them Interact Range and Currency Button Range. A mechanic can have a click range of its own.
    public RangeNode<int> ClickRange { get; set; } = new(24, 1, 100);
    public RangeNode<int> CurrencyRange { get; set; } = new(72, 1, 100);
    public ToggleNode ShowClickDistance { get; set; } = new(false);

    /// <summary>How many times the cursor is put on a target within one click, for when it is off it again before the click.</summary>
    public RangeNode<int> AimsPerClick { get; set; } = new(4, 1, 10);

    /// <summary>After this many misses in a row a target is left alone for RetryWaitMs.</summary>
    public RangeNode<int> ClickTries { get; set; } = new(3, 1, 20);
    public RangeNode<int> RetryWaitMs { get; set; } = new(2000, 100, 10_000);
    public ToggleNode VerifyCursorInGameWindowBeforeClick { get; set; } = new(true);

    public SmoothMouseSettings SmoothMouse { get; set; } = new();

    public ToggleNode ShowStatus { get; set; } = new(true);

    // In percent of the game window, so that it stays in place at another resolution. X is the middle of the text and Y its top.
    public RangeNode<float> StatusX { get; set; } = new(50f, 0f, 100f);
    public RangeNode<float> StatusY { get; set; } = new(96f, 0f, 100f);

    /// <summary>Starts and stops the log of every click, see ClickLog. Saved under its old name.</summary>
    [JsonProperty("ReachLogKey")]
    public HotkeyNodeV2 LogKey { get; set; } = new(Keys.NumPad3);

    // Mechanics
    // On by default, because the default Essences entry has orbs ticked that EssenceHelper should decide on.
    public ToggleNode UseEssenceHelperBridge { get; set; } = new(true);
}

/// <summary>Glides the mouse to a target and back instead of jumping.</summary>
[Submenu]
public sealed class SmoothMouseSettings
{
    public ToggleNode Enabled { get; set; } = new(true);

    /// <summary>For a long trip. Shorter ones take less, see SmoothPath.</summary>
    public RangeNode<int> MoveTimeMs { get; set; } = new(40, 10, 200);
    public RangeNode<int> ReturnTimeMs { get; set; } = new(40, 10, 200);

    /// <summary>The most that the curve bends, in percent of the distance.</summary>
    public RangeNode<int> Curve { get; set; } = new(6, 0, 30);

    /// <summary>How far it goes past the target before it corrects itself, in percent of the distance.</summary>
    public RangeNode<int> Overshoot { get; set; } = new(0, 0, 10);
}
