using SimpleClickIt.Clicking;
using SimpleClickIt.Essences;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

internal sealed class SettingsMenu(GameController gameController, SimpleClickItSettings settings, ClickGate gate, MechanicStore store, TargetFinder finder,
    EssenceHelperBridge essences)
{
    /// <summary>Each step of a click takes a frame, so a click takes noticeably longer below this.</summary>
    private const int LowFps = 70;

    private readonly MechanicsTab _mechanics = new(gameController, settings, store, finder, essences);
    private readonly PriorityTab _priority = new(settings, store);

    public void Draw()
    {
        if (gameController.Settings.CoreSettings.PerformanceSettings.TargetFps.Value is > 0 and < LowFps and var fps)
            Widgets.Text($"The core's Target FPS is {fps}. SimpleClickIt moves, checks and clicks one frame at a time, so clicking is slower below {LowFps}.", Widgets.ErrorColor);

        if (!ImGui.BeginTabBar("SimpleClickItTabs"))
            return;
        Tab("Controls", DrawControls);
        Tab("Mechanics", _mechanics.Draw);
        Tab("Priority", _priority.Draw);
        ImGui.EndTabBar();
    }

    private static void Tab(string name, Action draw)
    {
        if (!ImGui.BeginTabItem(name))
            return;
        ImGui.Spacing();
        draw();
        ImGui.EndTabItem();
    }

    private void DrawControls()
    {
        ImGui.SeparatorText("Both modes");
        DrawShared();
        ImGui.Spacing();
        if (!ImGui.BeginTabBar("ControlsTabs"))
            return;
        Tab("Hotkey", DrawHotkey);
        Tab("Lazy", DrawLazy);
        ImGui.EndTabBar();
    }

    private void DrawHotkey()
    {
        if (settings.LazyMode.Value)
            Widgets.Text("Lazy mode is on, so the click hotkey does nothing.", Widgets.HelpColor);
        Widgets.Hotkey("Click Hotkey", settings.ClickLabelKey, "Clicks for as long as this key is held.");
        Widgets.Toggle("Toggle Instead of Hold", settings.ClickHotkeyToggleMode, "Press the hotkey once to start clicking and again to stop.");
        Widgets.Toggle("Click What the Mouse Is On", settings.ClickOnManualUiHoverOnly,
            "Without holding the hotkey: point at something, and it is clicked if one of the mechanics wants it. The mouse is only moved to reach the currency buttons of essences.\n\nHolding the click hotkey still clicks everything as usual.");
        Widgets.Toggle("Verify Hover", settings.VerifyUIHoverWhenNotLazy,
            "Checks that the game sees the mouse on the right label before clicking. A little slower, but it prevents clicking the wrong thing. Lazy mode always does this.");
        Widgets.Slider("Time Between Clicks (ms)", settings.ClickFrequencyTarget, "Higher is slower.");
    }

    private void DrawLazy()
    {
        Widgets.Toggle("Lazy Mode", settings.LazyMode, "Clicks by itself, without a hotkey, unless one of the rules below pauses it.");
        Widgets.Hotkey("Toggle Pause Hotkey", settings.LazyModeDisableKey, "Press once to pause lazy mode and again to go on.");
        Widgets.Hotkey("Hold Pause Hotkey", settings.LazyModeHoldPauseKey,
            "Pauses lazy mode for as long as this key is held. Does nothing while the toggle hotkey has paused it.\n\nWith the same key for both, it only toggles.");
        Widgets.Slider("Time Between Clicks (ms)", settings.LazyModeClickLimiting, "Higher is slower.");
        Widgets.ToggleSlider("Put the Mouse Back", settings.RestoreCursorInLazyMode, settings.LazyModeRestoreCursorDelayMs, "after %d ms",
            "Moves the mouse back to where it was after each click, unless you have moved it since.");

        ImGui.Spacing();
        ImGui.SeparatorText("Pause: Player Actions");
        Widgets.Toggle("While the Left Mouse Button Is Held", settings.DisableLazyModeLeftClickHeld, "");
        Widgets.Toggle("While the Right Mouse Button Is Held", settings.DisableLazyModeRightClickHeld, "");
        Widgets.Toggle("While Using a Skill", settings.DisableLazyModeSkillInUse, "Pauses while your character uses any skill. Walking and interacting do not count.");
        ImGui.Spacing();
        ImGui.SeparatorText("Pause: Monsters Nearby");
        if (ImGui.BeginTable("MonsterRules", 5, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
        {
            DrawMonsterRules();
            ImGui.EndTable();
        }
        Widgets.Text("A count of 0 turns a rule off.", Widgets.NoteColor);

        ImGui.Spacing();
        ImGui.SeparatorText("Pause: Life, Energy Shield and Mana");
        if (ImGui.BeginTable("VitalRules", 6, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
        {
            Life? vitals = gameController.InGame && gameController.Player?.TryGetComponent(out Life life) == true ? life : null;
            VitalRule("Life", settings.LazyModeLifePercent, settings.LazyModeLifeFlat, vitals?.MaxHP);
            VitalRule("Energy Shield", settings.LazyModeEnergyShieldPercent, settings.LazyModeEnergyShieldFlat, vitals?.MaxES);
            VitalRule("Mana", settings.LazyModeManaPercent, settings.LazyModeManaFlat, vitals?.MaxMana);
            ImGui.EndTable();
        }
        ImGui.Spacing();
        ImGui.Separator();
        Widgets.Text("Being dead, the grace period after entering an area, sprinting, dodge rolling, a ritual in progress and a locked chest on screen always pause lazy mode.", Widgets.NoteColor);
    }

    private void DrawMonsterRules()
    {
        MonsterRule("Normal", settings.LazyModeNormalMonsterBlockCount, settings.LazyModeNormalMonsterBlockDistance, settings.LazyModeNormalMonsterPreview, settings.LazyModeNormalMonsterColor,
            (count, distance) => (settings.LazyModeNormalMonsterBlockCount, settings.LazyModeNormalMonsterBlockDistance) = (count, distance));
        MonsterRule("Magic", settings.LazyModeMagicMonsterBlockCount, settings.LazyModeMagicMonsterBlockDistance, settings.LazyModeMagicMonsterPreview, settings.LazyModeMagicMonsterColor,
            (count, distance) => (settings.LazyModeMagicMonsterBlockCount, settings.LazyModeMagicMonsterBlockDistance) = (count, distance));
        MonsterRule("Rare", settings.LazyModeRareMonsterBlockCount, settings.LazyModeRareMonsterBlockDistance, settings.LazyModeRareMonsterPreview, settings.LazyModeRareMonsterColor,
            (count, distance) => (settings.LazyModeRareMonsterBlockCount, settings.LazyModeRareMonsterBlockDistance) = (count, distance));
        MonsterRule("Unique", settings.LazyModeUniqueMonsterBlockCount, settings.LazyModeUniqueMonsterBlockDistance, settings.LazyModeUniqueMonsterPreview, settings.LazyModeUniqueMonsterColor,
            (count, distance) => (settings.LazyModeUniqueMonsterBlockCount, settings.LazyModeUniqueMonsterBlockDistance) = (count, distance));
    }

    private static void MonsterRule(string rarity, int count, int distance, ToggleNode preview, ColorNode color, Action<int, int> set)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("With");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100f);
        bool changed = ImGui.InputInt($"##{rarity}Count", ref count);
        ImGui.TableNextColumn();
        ImGui.TextUnformatted($"or more {rarity} monsters within");
        ImGui.TableNextColumn();
        ImGui.SetNextItemWidth(160f);
        changed |= ImGui.SliderInt($"##{rarity}Distance", ref distance, 1, 200);
        ImGui.TableNextColumn();
        Widgets.ColorPicker($"{rarity}Color", color);
        ImGui.TableNextColumn();
        Widgets.Toggle($"Show Preview##{rarity}Preview", preview, "Draws a circle of this size around your character.");
        if (changed)
            set(Math.Clamp(count, 0, 200), Math.Clamp(distance, 1, 200));
    }

    /// <param name="max">What the current character has at most, or null while there is none.</param>
    private static void VitalRule(string name, RangeNode<int> percent, RangeNode<int> flat, int? max)
    {
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted($"When {name} is below");
        ImGui.TableNextColumn();
        ImGui.SetNextItemWidth(160f);
        int value = percent.Value;
        if (ImGui.SliderInt($"##{name}Percent", ref value, percent.Min, percent.Max, "%d%%"))
            percent.Value = Math.Clamp(value, percent.Min, percent.Max);
        ImGui.TableNextColumn();
        ImGui.TextUnformatted("or less than");
        ImGui.TableNextColumn();
        ImGui.SetNextItemWidth(120f);
        value = flat.Value;
        if (ImGui.InputInt($"##{name}Flat", ref value))
            flat.Value = Math.Clamp(value, flat.Min, flat.Max);
        ImGui.TableNextColumn();
        ImGui.TextUnformatted($"/ {max?.ToString() ?? "-"}");
        ImGui.TableNextColumn();
        ImGui.TextDisabled("(?)");
        Widgets.HoverTip("Pauses lazy mode while it is lower than this. 0 is ignored. With both set, whichever is lower counts.");
    }

    private void DrawShared()
    {
        Widgets.Toggle("Stop While a Panel Is Open", settings.BlockOnOpenPanels,
            "No clicks while any panel is open: left and right panels, full screen panels such as the atlas or the passive tree, and dialogs.\n\nA paused game and the chat always stop clicking, whether this is on or off.");
        if (gate.OpenPanel() is { } panel)
        {
            // Behind the toggle, so that nothing below it moves when a panel opens.
            ImGui.SameLine();
            Widgets.Text($"Open right now: {panel}", Widgets.HelpColor, wrap: false);
        }
        Widgets.Toggle("Random Click Position", settings.RandomiseClickPosition,
            "Clicks a random spot on the part of the label that nothing covers. When off, it always clicks the centre, or the closest visible spot to it.");
        Widgets.Toggle("Click Near the Mouse", settings.ClickNearMouse,
            "Moves to the visible part of the label that is closest to where the mouse is, instead of its centre. With Random Click Position on, it clicks a random spot around there.\n\nWhat is clicked first still goes by the priority list.");
        Widgets.ToggleSlider("Search Radius", settings.ClickDistanceEnabled, settings.ClickDistance, "%d",
            "Only clicks what is this close to your character. When off, everything on screen counts.");
        ImGui.SameLine();
        Widgets.Toggle("Show Preview##ClickDistance", settings.ShowClickDistance, "Draws a green circle of this size around your character.");
        Widgets.Toggle("Humanise Mouse Movement", settings.HumaniseMouseMovement,
            "Moves the mouse along a slight curve with a smooth start and stop, at the pace of your Windows pointer speed. When off, it jumps.");
        Widgets.ToggleSlider("Random Delay", settings.RandomiseClickTiming, settings.RandomClickDelayMs, "up to %d ms", "Waits a random time before each click.");
        Widgets.Slider("Tries", settings.ClickTries,
            "How many times in a row the mouse may fail to get onto something before it is left alone for a while and the next thing gets its turn.");
        Widgets.Slider("Wait Before Trying Again (ms)", settings.RetryWaitMs,
            "How long something is left alone after its last try, or after clicking it for 5 seconds did nothing.");
        Widgets.Toggle("Only While the Mouse Is in the Game Window", settings.VerifyCursorInGameWindowBeforeClick,
            "No clicks while the mouse is outside of the game window, such as on a second screen.");
    }
}
