namespace SimpleClickIt.Clicking;

/// <summary>Whether the game is in a state to click in at all, whatever the mode.</summary>
internal sealed class ClickGate(GameController gameController, SimpleClickItSettings settings)
{
    private const int RefreshMs = 30;

    /// <summary>Start of the background textures of the pause screen, EscBgExpanded and, once minimised, EscBgCollapsed.</summary>
    private const string PauseTexture = "Art/Textures/Interface/2D/2DArt/UIImages/InGame/EscBg";

    /// <summary>These stop clicking whatever the settings say, like the pause screen, which the settings panel is opened from.</summary>
    private static readonly (string Name, Func<IngameUIElements, Element?> Read)[] AlwaysBlocking =
    [
        ("Chat", ui => ui.ChatTitlePanel),
        ("Settings", ui => ui.SettingsPanel)
    ];

    private static readonly (string Name, Func<IngameUIElements, Element?> Read)[] Panels =
    [
        ("Left panel", ui => ui.OpenLeftPanel),
        ("Right panel", ui => ui.OpenRightPanel),
        ("Inventory", ui => ui.InventoryPanel),
        ("Stash", ui => ui.StashElement),
        ("Guild stash", ui => ui.GuildStashElement),
        ("Merchant", ui => ui.OfflineMerchantPanel),
        ("World map", ui => ui.WorldMap),
        ("Passive tree", ui => ui.TreePanel),
        ("Atlas tree", ui => ui.AtlasTreePanel),
        ("Skills", ui => ui.SkillPanel),
        ("Social", ui => ui.SocialPanel),
        ("Challenges", ui => ui.ChallengesPanel),
        ("Help", ui => ui.HelpWindow),
        ("Shop", ui => ui.MicrotransactionShopWindow),
        ("Resurrect", ui => ui.ResurrectPanel),
        ("Dialog", ui => ui.NpcDialog),
        ("Sell", ui => ui.SellWindow),
        ("Sell", ui => ui.SellWindowHideout),
        ("Trade", ui => ui.TradeWindow),
        ("Purchase", ui => ui.PurchaseWindow),
        ("Purchase", ui => ui.PurchaseWindowHideout),
        ("Haggle", ui => ui.HaggleWindow),
        ("Quest reward", ui => ui.QuestRewardWindow),
        ("Popup", ui => ui.PopUpWindow),
        ("Instances", ui => ui.InstanceManagerPanel),
        ("Expedition", ui => ui.Expedition2Window),
        ("Ritual", ui => ui.RitualWindow),
        ("Ultimatum", ui => ui.UltimatumPanel),
        ("Sanctum", ui => ui.SanctumFloorWindow),
        ("Sanctum reward", ui => ui.SanctumRewardWindow),
        ("Currency exchange", ui => ui.CurrencyExchangePanel),
        ("Anointing", ui => ui.AnointingWindow),
        ("Disenchant", ui => ui.DisenchantWindow),
        ("Reforging bench", ui => ui.ReforgingBench),
        ("Salvage bench", ui => ui.SalvageBench),
        ("Gemcutting", ui => ui.GemcuttingWindow),
        ("Gemcutting", ui => ui.SupportGemcuttingWindow),
        ("Gemcutting", ui => ui.SpiritGemcuttingWindow),
        ("Well of Souls", ui => ui.WellOfSoulsWindow),
        ("Market", ui => ui.MarketPanel),
        ("Temple console", ui => ui.TempleConsolePanel),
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
            return FindOpenPanel(ui) is { } panel ? $"{panel} is open" : null;
        }
        catch (Exception)
        {
            return "Game state is unreadable";
        }
    }

    private string? FindOpenPanel(IngameUIElements ui)
    {
        if (IsPaused(ui))
            return "Pause screen";
        if (FirstOpen(AlwaysBlocking, ui) is { } always)
            return always;
        if (!settings.BlockOnOpenPanels.Value)
            return null;
        if (FirstOpen(Panels, ui) is { } panel)
            return panel;
        return ui.FullscreenPanels?.Exists(IsOpen) == true || ui.LargePanels?.Exists(IsOpen) == true ? "Panel" : null;
    }

    /// <summary>The pause screen can be minimised with the game still paused. The game states do not tell, so this looks for the screen itself.</summary>
    private static bool IsPaused(IngameUIElements ui)
        => ui.GameUI?.Children.Any(child => IsOpen(child) && child.TextureName?.StartsWith(PauseTexture, StringComparison.Ordinal) == true) == true;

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
