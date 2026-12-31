using SimpleClickIt.Clicking;
using SimpleClickIt.Essences;
using SimpleClickIt.Mechanics;
using SimpleClickIt.UI;

namespace SimpleClickIt;

public sealed class SimpleClickItPlugin : BaseSettingsPlugin<SimpleClickItSettings>
{
    private MechanicStore _store = null!;
    private TargetFinder _finder = null!;
    private EssenceHelperBridge _essences = null!;
    private ReachLog _reachLog = null!;
    private ClickLoop _loop = null!;
    private Overlay _overlay = null!;
    private SettingsMenu _menu = null!;

    public SimpleClickItPlugin() => Name = "SimpleClickIt";

    public override bool Initialise()
    {
        // The state of a key is only known once it is registered.
        Input.RegisterKey(Keys.LButton);
        Input.RegisterKey(Keys.RButton);
        foreach (HotkeyNodeV2 hotkey in new[] { Settings.LazyModeDisableKey, Settings.LazyModeHoldPauseKey, Settings.ReachLogKey })
        {
            HeldKey.Register(hotkey);
            hotkey.OnValueChanged += () => HeldKey.Register(hotkey);
        }

        Settings.RaiseShortDelay();
        _store = new MechanicStore(ConfigDirectory);
        ClickGate gate = new(GameController, Settings);
        Pacing pacing = new(Settings, () => GameController.IngameState?.ServerData?.Latency);
        MouseDriver mouse = new(GameController, Settings, pacing);
        ClickSpots spots = new(new HudAreas(GameController), Settings);
        ButtonClicker buttons = new(mouse, spots);
        InventoryReader inventory = new(GameController);
        Ranges ranges = new(Settings);
        _finder = new TargetFinder(GameController, _store, inventory, ranges) { FiltersFolder = Path.Combine(ConfigDirectory, "filters") };
        _essences = new EssenceHelperBridge(Settings, () => GameController.PluginBridge, () => EssenceHelperBridge.IsPluginEnabled(PluginManager));
        string logFolder = Path.Combine(ConfigDirectory, "logs");
        _reachLog = new ReachLog(GameController, Settings, logFolder, text => LogError(text));
        _loop = new ClickLoop(GameController, Settings, gate, new LazyBlocker(GameController, Settings), mouse, spots, _finder, buttons, _essences, _reachLog, inventory, ranges, pacing,
            text => LogError(text));
        _overlay = new Overlay(GameController, Graphics, Settings);
        _menu = new SettingsMenu(GameController, Settings, gate, _store, _finder, new EssenceHelperOptions(Settings, _essences), logFolder);
        return true;
    }

    public override void AreaChange(AreaInstance area)
    {
        _loop.Clear();
        _reachLog.Flush();
        _finder.Clear();
    }

    public override void Tick()
    {
        Widgets.ApplyLeftField();
        _store.SaveWhenIdle();
        _essences.Update();
        _loop.Update();
        _reachLog.Update();
    }

    public override void Render()
    {
        if (GameController.InGame)
            _overlay.Draw(_loop.Pause, _loop.Warning, _reachLog.Status);
    }

    public override void DrawSettings()
    {
        // Nothing is there to draw until the plugin has been turned on once.
        _essences?.Update();
        _menu?.Draw();
    }

    public override void OnClose()
    {
        SaveEverything();
        base.OnClose();
    }

    public override void OnUnload()
    {
        SaveEverything();
        base.OnUnload();
    }

    private void SaveEverything()
    {
        Widgets.ApplyField();
        _store?.SaveNow();
        _reachLog?.Flush();
    }
}
