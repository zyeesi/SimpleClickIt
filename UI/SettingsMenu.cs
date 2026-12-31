using SimpleClickIt.Clicking;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

internal sealed class SettingsMenu(GameController gameController, SimpleClickItSettings settings, ClickGate gate, MechanicStore store, TargetFinder finder,
    IMechanicOptions options, string logFolder)
{
    /// <summary>Each step of a click takes a frame, so a click takes noticeably longer below this.</summary>
    private const int LowFps = 70;

    private readonly MechanicsTab _mechanics = new(gameController, settings, store, finder, options);
    private readonly PriorityTab _priority = new(store);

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
        Widgets.Hotkey("On/Off Hotkey", settings.LazyModeDisableKey, "Turns clicking off, and on again. It is always on after a restart.");
        Widgets.Hotkey("Hold to Pause Hotkey", settings.LazyModeHoldPauseKey,
            "Pauses clicking for as long as this key is held.\n\nWith the same key for both, it only turns clicking on and off.");

        ImGui.Spacing();
        ImGui.SeparatorText("Status on Screen");
        Widgets.Toggle("Show Status", settings.ShowStatus, "Shows whether it is clicking, or why it is paused. Warnings are shown either way, at the same place.");
        Widgets.PercentSlider("X", settings.StatusX, "From left to right.");
        Widgets.PercentSlider("Y", settings.StatusY, "From top to bottom.");

        ImGui.Spacing();
        ImGui.SeparatorText("Clicking");
        Widgets.Slider("Click Range", settings.ClickRange,
            "Only clicks what is this close to your character. The game ignores most clicks from further away than 24.\n\nA mechanic can have a range of its own, under Edit in the Mechanics tab.");
        ImGui.SameLine();
        Widgets.Toggle("Show Preview##ClickDistance", settings.ShowClickDistance, "Draws a green circle of this size around your character.");
        Widgets.Slider("Currency Range", settings.CurrencyRange,
            "The same for the currency buttons on the labels of essences, strongboxes and chests, which work from further away.");
        Widgets.Slider("Time Between Clicks (ms)", settings.LazyModeClickLimiting, "Higher is slower.");

        ImGui.Spacing();
        ImGui.SeparatorText("Clicking the Same Thing Again");
        Widgets.Slider("Pause After a Click (ms)", settings.SameTargetWaitMs,
            "After a click, that one thing is left alone for this long, or for 3 times your latency if that is longer, so that the game can show what the click did. Anything else can be clicked in the meantime.");
        Widgets.Slider("Retries Before Giving Up", settings.RetriesBeforeGivingUp,
            "How many times something is clicked while it is still there, before it gives up on it for now. For currency, only clicks that did not use any count.");
        Widgets.Slider("Misses Before Giving Up", settings.ClickTries,
            "How many times in a row the mouse may fail to get onto something, so that nothing is clicked, before it gives up on it for now.");
        Widgets.Slider("Ignore After Giving Up (ms)", settings.RetryWaitMs,
            "How long something is ignored after giving up on it, for either of the two reasons above. Anything else can be clicked in the meantime.");

        ImGui.Spacing();
        ImGui.SeparatorText("Mouse");
        Widgets.ToggleSlider("Put the Mouse Back", settings.RestoreCursorInLazyMode, settings.LazyModeRestoreCursorDelayMs, "after %d ms",
            "Moves the mouse back to where it was after each click. If you moved it in the meantime, your movement is added.");
        DrawMouse();

        ImGui.Spacing();
        ImGui.SeparatorText("Pause: Panels and Windows");
        DrawWindows();

        ImGui.Spacing();
        ImGui.SeparatorText("Pause: Player Actions");
        Widgets.Toggle("While the Left Mouse Button Is Held", settings.DisableLazyModeLeftClickHeld, "");
        Widgets.Toggle("While the Right Mouse Button Is Held", settings.DisableLazyModeRightClickHeld, "");
        Widgets.Toggle("While Using a Skill", settings.DisableLazyModeSkillInUse, "Pauses while your character uses any skill. A dodge roll counts, walking and interacting do not.");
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
        Widgets.Text("Being dead, the grace period after entering an area, sprinting, a ritual in progress and a locked chest on screen always pause clicking.", Widgets.NoteColor);

        ImGui.Spacing();
        ImGui.SeparatorText("Reach Log");
        Widgets.Hotkey("Reach Log Hotkey", settings.ReachLogKey,
            "Starts a log of how far away things are when they are clicked, and what your character does then. Press it again to stop.\n\nSet the Click Range higher, such as 50, to also log what is out of reach.");
        if (ImGui.Button("Open Folder##ReachLog"))
            MechanicsTab.OpenFolder(logFolder);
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
        Widgets.HoverTip("Pauses clicking while it is lower than this. 0 is ignored. With both set, whichever is lower counts.");
    }

    private void DrawWindows()
    {
        Widgets.Toggle("Stop While a Panel Is Open", settings.BlockOnOpenPanels,
            "No clicks while any panel is open: left and right panels, full screen panels such as the atlas or the passive tree, and dialogs.\n\nA paused game and the chat always stop clicking, whether this is on or off.");
        if (gate.OpenPanel() is { } panel)
        {
            // Behind the toggle, so that nothing below it moves when a panel opens.
            ImGui.SameLine();
            Widgets.Text($"Open right now: {panel}", Widgets.HelpColor, wrap: false);
        }
        Widgets.Toggle("Only While the Mouse Is in the Game Window", settings.VerifyCursorInGameWindowBeforeClick,
            "No clicks while the mouse is outside of the game window, such as on a second screen.");
    }

    private void DrawMouse()
    {
        Widgets.Toggle("Random Click Position", settings.RandomiseClickPosition,
            "Clicks a random spot on the part of the label that nothing covers. When off, it always clicks the centre, or the closest visible spot to it.");
        Widgets.Toggle("Click Near the Mouse", settings.ClickNearMouse,
            "Moves to the visible part of the label that is closest to where the mouse is, instead of its centre. With Random Click Position on, it clicks a random spot around there.\n\nWhat is clicked first still goes by the priority list.");
        Widgets.Toggle("Humanise Mouse Movement", settings.HumaniseMouseMovement,
            "Moves the mouse along a slight curve with a smooth start and stop, at the pace of your Windows pointer speed. When off, it jumps.");
        Widgets.ToggleSlider("Random Delay", settings.RandomiseClickTiming, settings.RandomClickDelayMs, "up to %d ms", "Waits a random time before each click.");
        Widgets.Slider("Aims per Click", settings.AimsPerClick,
            "When a label or your mouse moves so that the mouse is no longer on the target, it aims at it again right away. This is how many times it aims in total before it leaves the target for now. 1 never aims again.");
    }
}
