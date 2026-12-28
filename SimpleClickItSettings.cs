using ExileCore2.Shared.Interfaces;

namespace SimpleClickIt;

/// <summary>Everything that is not part of a mechanic. The mechanics have files of their own, see MechanicStore.</summary>
public sealed class SimpleClickItSettings : ISettings
{
    public ToggleNode Enable { get; set; } = new(false);

    // Hotkey mode
    public HotkeyNodeV2 ClickLabelKey { get; set; } = new(Keys.F1);
    public ToggleNode ClickHotkeyToggleMode { get; set; } = new(false);
    public ToggleNode ClickOnManualUiHoverOnly { get; set; } = new(false);
    public ToggleNode VerifyUIHoverWhenNotLazy { get; set; } = new(false);
    public RangeNode<int> ClickFrequencyTarget { get; set; } = new(80, 80, 250);

    // Lazy mode
    public ToggleNode LazyMode { get; set; } = new(true);
    public RangeNode<int> LazyModeClickLimiting { get; set; } = new(80, 80, 1000);
    /// <summary>Pressed once to pause and again to go on.</summary>
    public HotkeyNodeV2 LazyModeDisableKey { get; set; } = new(Keys.F3);

    /// <summary>Pauses for as long as it is held.</summary>
    public HotkeyNodeV2 LazyModeHoldPauseKey { get; set; } = new(Keys.LMenu);

    /// <summary>With the same key for both, it only toggles.</summary>
    [JsonIgnore]
    public bool HasOneLazyPauseKey => LazyModeDisableKey.Value == LazyModeHoldPauseKey.Value;

    public ToggleNode RestoreCursorInLazyMode { get; set; } = new(true);
    public RangeNode<int> LazyModeRestoreCursorDelayMs { get; set; } = new(20, 0, 40);
    public ToggleNode DisableLazyModeLeftClickHeld { get; set; } = new(true);
    public ToggleNode DisableLazyModeRightClickHeld { get; set; } = new(true);
    public ToggleNode DisableLazyModeSkillInUse { get; set; } = new(true);
    public int LazyModeNormalMonsterBlockCount { get; set; }
    public int LazyModeNormalMonsterBlockDistance { get; set; } = 50;
    public ToggleNode LazyModeNormalMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeNormalMonsterColor { get; set; } = new(Color.White);
    public int LazyModeMagicMonsterBlockCount { get; set; } = 3;
    public int LazyModeMagicMonsterBlockDistance { get; set; } = 50;
    public ToggleNode LazyModeMagicMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeMagicMonsterColor { get; set; } = new(Color.FromArgb(255, 80, 130, 255));
    public int LazyModeRareMonsterBlockCount { get; set; } = 1;
    public int LazyModeRareMonsterBlockDistance { get; set; } = 50;
    public ToggleNode LazyModeRareMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeRareMonsterColor { get; set; } = new(Color.Yellow);
    public int LazyModeUniqueMonsterBlockCount { get; set; } = 1;
    public int LazyModeUniqueMonsterBlockDistance { get; set; } = 75;
    public ToggleNode LazyModeUniqueMonsterPreview { get; set; } = new(false);
    public ColorNode LazyModeUniqueMonsterColor { get; set; } = new(Color.Red);
    public RangeNode<int> LazyModeLifePercent { get; set; } = new(0, 0, 100);
    public RangeNode<int> LazyModeLifeFlat { get; set; } = new(0, 0, 100_000);
    public RangeNode<int> LazyModeEnergyShieldPercent { get; set; } = new(0, 0, 100);
    public RangeNode<int> LazyModeEnergyShieldFlat { get; set; } = new(0, 0, 100_000);
    public RangeNode<int> LazyModeManaPercent { get; set; } = new(0, 0, 100);
    public RangeNode<int> LazyModeManaFlat { get; set; } = new(0, 0, 100_000);

    // Both modes
    public ToggleNode BlockOnOpenPanels { get; set; } = new(true);
    public ToggleNode RandomiseClickPosition { get; set; } = new(true);
    public ToggleNode ClickNearMouse { get; set; } = new(true);
    public ToggleNode ClickDistanceEnabled { get; set; } = new(true);
    public RangeNode<int> ClickDistance { get; set; } = new(25, 0, 300);
    public ToggleNode ShowClickDistance { get; set; } = new(false);
    public ToggleNode HumaniseMouseMovement { get; set; } = new(false);
    public ToggleNode RandomiseClickTiming { get; set; } = new(true);
    public RangeNode<int> RandomClickDelayMs { get; set; } = new(5, 5, 50);

    /// <summary>After this many misses in a row a target is left alone for RetryWaitMs.</summary>
    public RangeNode<int> ClickTries { get; set; } = new(3, 1, 20);
    public RangeNode<int> RetryWaitMs { get; set; } = new(2000, 100, 10_000);
    public ToggleNode VerifyCursorInGameWindowBeforeClick { get; set; } = new(true);
    public ToggleNode PauseAfterOpeningBasicChests { get; set; } = new(true);
    public RangeNode<int> PauseAfterOpeningBasicChestsInitialDelayMs { get; set; } = new(500, 100, 1500);
    public RangeNode<int> PauseAfterOpeningBasicChestsQuietWindowMs { get; set; } = new(500, 100, 2000);

    // Mechanics
    public RangeNode<int> MechanicPriorityDistancePenalty { get; set; } = new(25, 0, 100);
    public ToggleNode UseEssenceHelperBridge { get; set; } = new(false);

    // While the bridge is on, these replace the entries of the Essences mechanic, which stay as they are.
    public ToggleNode EssenceHelperExalt { get; set; } = new(true);
    public ToggleNode EssenceHelperCorrupt { get; set; } = new(true);
    public ToggleNode EssenceHelperRelease { get; set; } = new(true);
}
