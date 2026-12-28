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
    private ClickLoop _loop = null!;
    private Overlay _overlay = null!;
    private SettingsMenu _menu = null!;

    public SimpleClickItPlugin() => Name = "SimpleClickIt";

    public override bool Initialise()
    {
        // The state of a key is only known once it is registered.
        Input.RegisterKey(Keys.LButton);
        Input.RegisterKey(Keys.RButton);
        foreach (HotkeyNodeV2 hotkey in new[] { Settings.ClickLabelKey, Settings.LazyModeDisableKey, Settings.LazyModeHoldPauseKey })
        {
            HeldKey.Register(hotkey);
            hotkey.OnValueChanged += () => HeldKey.Register(hotkey);
        }

        _store = new MechanicStore(ConfigDirectory);
        ClickGate gate = new(GameController, Settings);
        MouseDriver mouse = new(GameController, Settings);
        ClickSpots spots = new(new HudAreas(GameController), Settings);
        ButtonClicker buttons = new(mouse, spots);
        _finder = new TargetFinder(GameController, Settings, _store, new InventoryReader(GameController)) { FiltersFolder = Path.Combine(ConfigDirectory, "filters") };
        _essences = new EssenceHelperBridge(Settings, () => GameController.PluginBridge, () => EssenceHelperBridge.IsPluginEnabled(PluginManager));
        _loop = new ClickLoop(GameController, Settings, gate, new LazyBlocker(GameController, Settings), mouse, spots, _finder, buttons, _essences,
            text => LogError(text));
        _overlay = new Overlay(GameController, Graphics, Settings);
        _menu = new SettingsMenu(GameController, Settings, gate, _store, _finder, _essences);
        return true;
    }

    public override void AreaChange(AreaInstance area)
    {
        _loop.Clear();
        _finder.Clear();
    }

    public override void Tick()
    {
        _store.SaveWhenIdle();
        _essences.Update();
        _loop.Update();
    }

    public override void Render()
    {
        if (GameController.InGame)
            _overlay.Draw(_loop.LazyPause, Settings.UseEssenceHelperBridge.Value ? _essences.Warning : null);
    }

    public override void DrawSettings()
    {
        // Nothing is there to draw until the plugin has been turned on once.
        _essences?.Update();
        _menu?.Draw();
    }

    public override void OnClose()
    {
        _store?.SaveNow();
        base.OnClose();
    }

    public override void OnUnload()
    {
        _store?.SaveNow();
        base.OnUnload();
    }
}
