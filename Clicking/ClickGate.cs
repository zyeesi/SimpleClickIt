using SimpleClickIt.Offsets;

namespace SimpleClickIt.Clicking;

/// <summary>Whether the game is in a state to click in at all.</summary>
internal sealed class ClickGate(GameController gameController, SimpleClickItSettings settings)
{
    private const int RefreshMs = 30;

    /// <summary>Both bytes of GameOffsets.IngameDataPaused are 1.</summary>
    private const ushort Paused = 0x0101;

    /// <summary>Where a side panel has its title, such as "The Market".</summary>
    private const int TitleIndex = 1;

    /// <summary>These stop clicking whatever the settings say.</summary>
    private static readonly (string Name, Func<IngameUIElements, Element?> Read)[] AlwaysBlocking =
    [
        ("Chat", ui => ui.ChatTitlePanel),
        ("Settings", ui => ui.SettingsPanel)
    ];

    /// <summary>Windows that are in none of the lists the HUD has for open panels, and the two trees, which only their property tells apart.</summary>
    private static readonly (string Name, Func<IngameUIElements, Element?> Read)[] Windows =
    [
        ("Passive tree", ui => ui.TreePanel),
        ("Atlas tree", ui => ui.AtlasTreePanel),
        ("Dialog", ui => ui.NpcDialog),
        ("Popup", ui => ui.PopUpWindow),
        ("Quest reward", ui => ui.QuestRewardWindow),
        ("Resurrect", ui => ui.ResurrectPanel),
        ("Instances", ui => ui.InstanceManagerPanel),
        ("Shop", ui => ui.MicrotransactionShopWindow),
        ("Expedition", ui => ui.Expedition2Window),
        ("Ultimatum", ui => ui.UltimatumPanel),
        ("Anointing", ui => ui.AnointingWindow),
        ("Reforging bench", ui => ui.ReforgingBench),
        ("Salvage bench", ui => ui.SalvageBench),
        ("Temple offering", ui => ui.TempleOfferingWindow),
        ("Conquerors army", ui => ui.ConquerorsArmyWindow),
        ("Conquerors battle", ui => ui.ConquerorsBattleWindow),
        ("Conquerors confirmation", ui => ui.ConquerorsConfirmationWindow),
        ("Conquerors forgemark", ui => ui.ConquerorsForgemarkWindow),
        ("Conquerors town", ui => ui.ConquerorsTownWindow)
    ];

    private string? _reason = "Not ready";
    private long _checkedAt = long.MinValue / 2;

    /// <summary>Why nothing may be clicked right now, or null. Reading every panel takes a while, so the answer is kept for a moment.</summary>
    /// <param name="fresh">Right before a click, check again.</param>
    public string? GetReason(bool fresh = false)
    {
        long now = Environment.TickCount64;
        if (fresh || now - _checkedAt >= RefreshMs)
        {
            _reason = Check();
            _checkedAt = now;
        }
        return _reason;
    }

    /// <summary>The open panel that stops clicking right now, or null. For the settings menu, which takes the focus away from the game.</summary>
    public string? OpenPanel()
    {
        try
        {
            return gameController.InGame && gameController.IngameState?.IngameUi is { } ui ? FindOpenPanel(ui) : null;
        }
        catch (Exception)
        {
            return "Something unreadable";
        }
    }

    /// <summary>A state that cannot be read never counts as permission to click.</summary>
    private string? Check()
    {
        try
        {
            if (!gameController.Window.IsForeground())
                return "Game is not in front";
            if (!gameController.InGame || gameController.IsLoading || gameController.IngameState?.IngameUi is not { } ui || gameController.Player == null)
                return "Not in game";
            if (gameController.Area.CurrentArea is not { } area)
                return "Area is not known";
            if (area.IsTown || area.IsHideout || area.IsPeaceful)
                return "In town or hideout";
            if (FindOpenPanel(ui) is { } panel)
                return $"{panel} is open";
            return IsPaused() ? "Game is paused" : null;
        }
        catch (Exception)
        {
            return "Game state is unreadable";
        }
    }

    private string? FindOpenPanel(IngameUIElements ui)
    {
        if (FirstOpen(AlwaysBlocking, ui) is { } always)
            return always;
        if (!settings.BlockOnOpenPanels.Value)
            return null;
        return SidePanel(ui.OpenLeftPanel, "Left panel")
            ?? SidePanel(ui.OpenRightPanel, "Right panel")
            ?? FirstOpen(Windows, ui)
            ?? FirstOpen(ui.FullscreenPanels)
            ?? FirstOpen(ui.LargePanels);
    }

    /// <summary>The game keeps whichever panel is open on a side in one place, so this covers all of them: inventory, stash, skills, market and so on.</summary>
    private static string? SidePanel(Element? panel, string fallback)
    {
        if (!IsOpen(panel))
            return null;
        string? title = panel!.ChildCount > TitleIndex ? panel.GetChildAtIndex(TitleIndex)?.TextNoTags : null;
        return PanelNames.IsTitle(title) ? title!.Trim() : fallback;
    }

    private static string? FirstOpen(List<Element>? panels)
        => panels?.Find(IsOpen) is { } panel ? PanelNames.FromType(panel.GetType().Name) : null;

    private bool IsPaused() => gameController.Memory.Read<ushort>(gameController.IngameState.Data.Address + GameOffsets.IngameDataPaused) == Paused;

    private static string? FirstOpen((string Name, Func<IngameUIElements, Element?> Read)[] panels, IngameUIElements ui)
    {
        foreach ((string name, Func<IngameUIElements, Element?> read) in panels)
        {
            if (IsOpen(read(ui)))
                return name;
        }
        return null;
    }

    private static bool IsOpen(Element? panel) => panel is { Address: not 0, IsVisible: true };
}
