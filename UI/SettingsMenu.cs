using SimpleClickIt.Clicking;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

internal sealed class SettingsMenu(GameController gameController, SimpleClickItSettings settings, ClickGate gate, MechanicStore store, TargetFinder finder,
    IMechanicOptions options, string logFolder)
{
    /// <summary>Each step of a click takes a frame, so a click takes noticeably longer below this.</summary>
    private const int LowFps = 70;

    /// <summary>Where the settings about clicking something again are in the flow chart.</summary>
    private const int ClickStep = 7;

    private const float StepSlider = 170f, BranchSlider = 130f;

    private readonly FlowChart _flow = new();

    // The pauses whose settings are shown, by name.
    private readonly HashSet<string> _openPauses = [];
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
        Widgets.Text("This is what happens from top to bottom, over and over. Each setting is in the step that it changes. Times marked as fixed have no setting.", Widgets.NoteColor);
        ImGui.Spacing();
        DrawFlow();

        ImGui.Spacing();
        ImGui.SeparatorText("Status on Screen");
        Widgets.Toggle("Show Status", settings.ShowStatus, "Shows whether it is clicking, or why it is paused. Warnings are shown either way, at the same place.");
        Widgets.PercentSlider("X", settings.StatusX, "From left to right.");
        Widgets.PercentSlider("Y", settings.StatusY, "From top to bottom.");

        ImGui.Spacing();
        ImGui.SeparatorText("Logging");
        Widgets.Hotkey("Logging Hotkey", settings.LogKey,
            "Writes down every click until you press it again, such as for one map: what was clicked and from how far away, what your character did then, and whether it worked. Clicks that were called off are in it too, with the reason.\n\nEach log is a .csv file in the folder below. It is only there to find out why something isn't clicked well.");
        if (ImGui.Button("Open Folder##Logs"))
            MechanicsTab.OpenFolder(logFolder);
    }

    private void DrawFlow()
    {
        // A setting of another step: its name, its value, and where it is.
        string pause = $"**Pause After a Click** ({settings.SameTargetWaitMs.Value} ms, step {ClickStep})";
        string ignored = $"**Ignore After Giving Up** ({settings.RetryWaitMs.Value} ms, step {ClickStep})";
        bool putsBack = settings.RestoreCursorInLazyMode.Value, goesStraight = putsBack && settings.GoStraightToNext.Value;

        _flow.Begin();
        _flow.Step("Is it turned on?", isQuestion: true, DrawKeys);
        _flow.Down("Yes");

        _flow.Step("Does anything pause it?", isQuestion: true, DrawPauses);
        _flow.Down("No");

        _flow.Step("Is there something to click within range?", isQuestion: true, DrawRanges,
            ("Several things", () => Note("The Priority tab decides which comes first. Within the same mechanic it is the one closest to your character.")));
        _flow.Down("Yes");

        _flow.Step("Move the mouse to it", isQuestion: false, DrawMove,
            ("It is fully covered", () => Note("It is skipped for now, and the next one is tried.")));
        _flow.Down("The mouse is there");

        _flow.Step("Does your character still have a click waiting?", isQuestion: true,
            () => Note("While your character is busy with one thing, the game remembers one more click. Another click would replace that one."),
            ("Yes", () => Note($"It waits until your character starts on what was clicked last, but doesn't wait for it to finish. If it never starts, it goes on after {pause}.")),
            ("It has **Wait for Interaction to Finish** (Mechanics > Edit > How to click)", () => Note("It waits until your character has finished the last thing, and nothing else is clicked until it has finished this one. On for levers by default.")));
        _flow.Down("No");

        _flow.Step("Is the mouse on it?", isQuestion: true,
            () => Note($"Gives the game {MouseDriver.SettleMs} ms to notice the mouse, and then waits for up to {Pacing.RoundTrips} times your latency until it shows that the mouse is on it (both fixed). A currency button that it can't tell by its picture is looked for by its tooltip, for up to {ButtonClicker.SearchMs} ms (fixed)."),
            ("The label or your mouse moved", () =>
            {
                Widgets.Slider("Aims per Click", settings.AimsPerClick,
                    "It aims again right away. This is how many times it aims in total. 1 never aims again.\n\nDefault: 4", width: BranchSlider);
                Note($"After the last one, it is left alone for {pause}.");
            }),
            ("The game does not see the mouse on it", () =>
            {
                Widgets.Slider("Misses Before Giving Up", settings.ClickTries,
                    "How many times in a row this may happen with the same thing. Nothing is clicked when it does.\n\nDefault: 3", width: BranchSlider);
                Note($"After the last one, it is ignored for {ignored}.");
            }));
        _flow.Down("Yes");

        _flow.Step("Click", isQuestion: false,
            () => Widgets.Slider("Stay After a Click", settings.StayAfterClickMs,
                "The mouse stays on what it clicked for this long, so that the game notices the click before the mouse leaves.\n\nDefault: 20 ms", "%d ms", StepSlider),
            ("It is still there afterwards", () =>
            {
                Widgets.Slider("Pause After a Click", settings.SameTargetWaitMs,
                    "It is left alone for this long, or for 3 times your latency if that is longer, so that the game can show what the click did. Then it can be clicked again. Anything else can be clicked in the meantime.\n\nDefault: 200 ms",
                    "%d ms", BranchSlider);
                Widgets.Slider("Retries Before Giving Up", settings.RetriesBeforeGivingUp,
                    "How many times it is clicked while it is still there. For currency, only clicks that did not use any count.\n\nDefault: 5", width: BranchSlider);
                Widgets.Slider("Ignore After Giving Up", settings.RetryWaitMs,
                    "How long it is ignored after the last retry, or after too many misses. Anything else can be clicked in the meantime.\n\nDefault: 2000 ms",
                    "%d ms", BranchSlider);
            }));
        _flow.Down("Clicked");

        _flow.Step("Where does the mouse go?", isQuestion: true, DrawAfterClick,
            ("There is more to click", () => Note(goesStraight ? "The mouse goes straight on with step 3."
                : putsBack ? "The mouse goes back first. Once your character starts on what was clicked last, it goes on with step 2."
                : "Once your character starts on what was clicked last, it goes on with step 2 from where the mouse is.")),
            ("Nothing more to click", () => Note(putsBack ? "The mouse goes back to where you had it, plus what you moved it in the meantime." : "The mouse stays where it is.")));
        _flow.Back(2);
    }

    private static void Note(string text) => Widgets.RichText(text, Widgets.NoteColor);

    private void DrawKeys()
    {
        Widgets.Hotkey("On/Off Hotkey", settings.LazyModeDisableKey, "Turns clicking off, and on again. It is always on after a restart.");
        Widgets.Hotkey("Hold to Pause Hotkey", settings.LazyModeHoldPauseKey,
            "Pauses clicking for as long as this key is held.\n\nWith the same key for both, it only turns clicking on and off.");
    }

    /// <summary>Something that can pause clicking. It is in one of two columns, as in the Mechanics tab.</summary>
    /// <param name="Details">Its own settings, or null when there are none.</param>
    private sealed record Pause(string Name, ToggleNode Node, string Tip, Action? Details = null);

    private IEnumerable<Pause> Pauses()
    {
        string openPanel = gate.OpenPanel() is { } panel ? $" (now: {panel})" : "";
        return
        [
            new($"Panel Open{openPanel}", settings.BlockOnOpenPanels,
                "Left and right panels, full screen panels such as the atlas or the passive tree, and dialogs."),
            new("Mouse Outside the Game", settings.VerifyCursorInGameWindowBeforeClick, "The mouse is not in the game window, such as on a second screen."),
            new("Left Mouse Button Held", settings.DisableLazyModeLeftClickHeld, ""),
            new("Right Mouse Button Held", settings.DisableLazyModeRightClickHeld, ""),
            new("Using a Skill", settings.DisableLazyModeSkillInUse, "Any skill of your character. A dodge roll counts, walking and interacting do not."),
            new("Sprinting", settings.PauseWhileSprinting, "Hardly anything can be picked up while sprinting."),
            new("Grace Period", settings.PauseInGracePeriod, "The time after entering an area in which monsters leave you alone. A click ends it."),
            new("Locked Chest on Screen", settings.PauseNearLockedChests, "Some chests need a key. While one of those is on screen, this pauses everything, instead of only skipping that chest.\n\nIt comes from the previous plugin, and I'm too lazy to fix it for now."),
            new("Monsters Nearby", settings.PauseNearMonsters, $"{MonsterSummary()}\n\nClick it to change this.", DrawMonsters),
            new("Low Life, ES or Mana", settings.PauseOnLowVitals, $"{VitalSummary()}\n\nClick it to change this.", DrawVitals)
        ];
    }

    private void DrawPauses()
    {
        Note("When something does, also halfway through a click, nothing is clicked and the mouse goes back. The arrows move something to the other column.");
        Note($"Skills and held mouse buttons are checked in every frame, open panels every {ClickGate.RefreshMs} ms and once more right before a click, whether the mouse is in the game before each new target, and the rest every {LazyBlocker.RefreshMs} ms (fixed).");
        List<Pause> pauses = [.. Pauses()];
        Pause? moved = null;
        if (ImGui.BeginTable("Pauses", 2, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInnerV))
        {
            ImGui.TableNextRow();
            MechanicsTab.Header(0, "Pauses", Widgets.ClickHeader);
            MechanicsTab.Header(1, "Doesn't Pause", Widgets.DontClickHeader);
            ImGui.TableNextRow();
            foreach (bool isOn in new[] { true, false })
            {
                ImGui.TableSetColumnIndex(isOn ? 0 : 1);
                foreach (Pause pause in pauses.Where(pause => pause.Node.Value == isOn))
                {
                    string name = pause.Details == null ? pause.Name : $"{pause.Name} [{(_openPauses.Contains(pause.Name) ? "^" : "v")}]";
                    (bool isMoved, bool isClicked) = Widgets.TransferRow(name, $"Pause{pause.Name}", isOn, "Move only this", pause.Tip);
                    if (isMoved)
                        moved = pause;
                    if (isClicked && pause.Details != null && !_openPauses.Remove(pause.Name))
                        _openPauses.Add(pause.Name);
                }
            }
            ImGui.EndTable();
        }

        foreach (Pause pause in pauses.Where(pause => pause.Details != null && _openPauses.Contains(pause.Name)))
        {
            ImGui.SeparatorText(pause.Name);
            ImGui.BeginDisabled(!pause.Node.Value);
            pause.Details!();
            ImGui.EndDisabled();
        }

        ImGui.SeparatorText("Always Pauses");
        foreach (string text in new[] { "You are dead", "You are in a town or hideout", "The game is paused, loading or not in front", "The chat or the game's options are open" })
        {
            ImGui.Bullet();
            Note(text);
        }

        // Only now, because it moves a row to the other column.
        if (moved != null)
            moved.Node.Value = !moved.Node.Value;
    }

    private void DrawMonsters()
    {
        if (ImGui.BeginTable("MonsterRules", 5, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
        {
            DrawMonsterRules();
            ImGui.EndTable();
        }
        Note("A count of 0 turns a rule off. An entry can ignore monsters with **Bypass Monsters Nearby** (Mechanics > Edit > How to click).");
    }

    private void DrawVitals()
    {
        if (ImGui.BeginTable("VitalRules", 6, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
        {
            Life? vitals = gameController.InGame && gameController.Player?.TryGetComponent(out Life life) == true ? life : null;
            VitalRule("Life", settings.LazyModeLifePercent, settings.LazyModeLifeFlat, vitals?.MaxHP);
            VitalRule("Energy Shield", settings.LazyModeEnergyShieldPercent, settings.LazyModeEnergyShieldFlat, vitals?.MaxES);
            VitalRule("Mana", settings.LazyModeManaPercent, settings.LazyModeManaFlat, vitals?.MaxMana);
            ImGui.EndTable();
        }
        Note("An entry can ignore these with **Bypass Life, ES and Mana** (Mechanics > Edit > How to click).");
    }

    private string MonsterSummary()
    {
        (string Name, int Count, int Distance)[] rules =
        [
            ("Normal", settings.LazyModeNormalMonsterBlockCount, settings.LazyModeNormalMonsterBlockDistance),
            ("Magic", settings.LazyModeMagicMonsterBlockCount, settings.LazyModeMagicMonsterBlockDistance),
            ("Rare", settings.LazyModeRareMonsterBlockCount, settings.LazyModeRareMonsterBlockDistance),
            ("Unique", settings.LazyModeUniqueMonsterBlockCount, settings.LazyModeUniqueMonsterBlockDistance)
        ];
        return Summary(rules.Where(rule => rule.Count > 0).Select(rule => $"{rule.Count} {rule.Name} within {rule.Distance}"));
    }

    private string VitalSummary()
    {
        (string Name, int Percent, int Flat)[] rules =
        [
            ("Life", settings.LazyModeLifePercent.Value, settings.LazyModeLifeFlat.Value),
            ("Energy Shield", settings.LazyModeEnergyShieldPercent.Value, settings.LazyModeEnergyShieldFlat.Value),
            ("Mana", settings.LazyModeManaPercent.Value, settings.LazyModeManaFlat.Value)
        ];
        return Summary(rules.Where(rule => rule.Percent > 0 || rule.Flat > 0)
            .Select(rule => $"{rule.Name} below {(rule.Percent > 0 ? $"{rule.Percent}%" : "")}{(rule is { Percent: > 0, Flat: > 0 } ? " or " : "")}{(rule.Flat > 0 ? rule.Flat : "")}"));
    }

    private static string Summary(IEnumerable<string> rules) => string.Join(", ", rules) is { Length: > 0 } text ? text : "off";

    private void DrawRanges()
    {
        Widgets.Slider("Interact Range", settings.ClickRange,
            "How close your character has to be to pick something up, open it or use it. The game ignores most clicks from further away than 24.\n\nA mechanic can have a range of its own, under Edit in the Mechanics tab.\n\nDefault: 24", width: StepSlider);
        ImGui.SameLine();
        Widgets.Toggle("Preview##ClickDistance", settings.ShowClickDistance, "Draws a green circle of this size around your character.");
        Widgets.Slider("Currency Button Range", settings.CurrencyRange,
            "How close your character has to be to click the currency buttons on the labels of essences, strongboxes and chests. They work from further away than opening does.\n\nDefault: 72", width: StepSlider);
        Widgets.Toggle("Click Near Mouse", settings.OnlyNearMouse,
            "Only clicks a label or object once it comes within the Mouse Radius, so you choose what is clicked by moving your mouse near it. It also has to be within the range of your character above.\n\nWhen off, everything within range of your character is clicked, wherever your mouse is.\n\nDefault: off");
        ImGui.Indent();
        ImGui.BeginDisabled(!settings.OnlyNearMouse.Value);
        Widgets.Slider("Mouse Radius", settings.NearMouseRadius,
            "How far from your mouse a label or object can be, in the same units as the Interact Range. It is enough when the edge of a label is within it.\n\nDefault: 15", width: StepSlider);
        ImGui.SameLine();
        Widgets.Toggle("Preview##MouseRadius", settings.ShowMouseRadius, "Draws a light blue circle of this size around your mouse.");
        ImGui.EndDisabled();
        ImGui.Unindent();
        Note($"When nothing was clicked, it looks again after {ClickLoop.IdleMs} ms (fixed). Items that don't fit in your inventory are left out, which is read every {InventoryReader.RefreshMs} ms (fixed).");

        ImGui.SeparatorText("Exception");
        ImGui.Bullet();
        Note($"During a ritual, it also has to be within {RitualCircle.Radius} of the altar (fixed), which is inside of the circle. Labels outside of it still show, but you can't click them until the ritual is over.");
    }

    private void DrawMove()
    {
        Widgets.Toggle("Random Click Position", settings.RandomiseClickPosition,
            "Clicks a random spot on the part of the label that nothing covers. When off, it always clicks the centre, or the closest visible spot to it.\n\nDefault: on");
        Widgets.Toggle("Click the Closest Part of a Label", settings.ClickNearestPart,
            "Clicks a label at the visible part that is closest to your mouse, so that the mouse doesn't travel across the whole label first. With Random Click Position on, it clicks a random spot around there.\n\nThis only changes where a label is clicked, not which one.\n\nDefault: on");
        SmoothMouseSettings smooth = settings.SmoothMouse;
        Widgets.Toggle("Smooth Mouse Movement", smooth.Enabled,
            "Glides the mouse to what it clicks and back, instead of jumping. What you move the mouse in the meantime is added, so it ends up where you were going.\n\nYour mouse is away from where you aim for longer than with jumps.\n\nDefault: on");
        ImGui.Indent();
        ImGui.BeginDisabled(!smooth.Enabled.Value);
        Widgets.Slider("Move Time", smooth.MoveTimeMs,
            "How long the way to a target takes when it is far away, which is half the height of the game window or more. A shorter way takes less, down to half of this.\n\nDefault: 40 ms", "%d ms", StepSlider);
        Widgets.Slider("Curve", smooth.Curve,
            "How much the way can bend to the side, in percent of its length. Each one bends a little differently. 0 is a straight line.\n\nDefault: 6%", "%d%%", StepSlider);
        Widgets.Slider("Overshoot", smooth.Overshoot,
            "How far the mouse goes past the target before it comes back to it, in percent of the way. It only clicks once it is back on the target. 0 goes straight to it.\n\nDefault: 0%", "%d%%", StepSlider);
        ImGui.EndDisabled();
        ImGui.Unindent();
        Note("Once the mouse is there, it moves along with the target in every frame until it has clicked, so it stays on it while you run. What you move the mouse in the meantime is added when it goes back.");
    }

    private void DrawAfterClick()
    {
        Widgets.Toggle("Put the Mouse Back", settings.RestoreCursorInLazyMode,
            "Moves the mouse back to where it was after a click. If you moved it in the meantime, your movement is added.\n\nDefault: on");
        ImGui.Indent();
        ImGui.BeginDisabled(!settings.RestoreCursorInLazyMode.Value);
        Widgets.Toggle("Go Straight to the Next Target", settings.GoStraightToNext,
            "With several things to click, the mouse goes from one to the next and is only put back after the last one. When off, it is put back after each click.\n\nOnly used with Put the Mouse Back on.\n\nDefault: on");
        ImGui.BeginDisabled(!settings.SmoothMouse.Enabled.Value);
        Widgets.Slider("Smooth Mouse Return Time", settings.SmoothMouse.ReturnTimeMs,
            "How long the mouse takes to glide back when it is far, which is half the height of the game window or more. A shorter way takes less, down to half of this.\n\nOnly used with Smooth Mouse Movement (step 4) on.\n\nDefault: 40 ms", "%d ms", StepSlider);
        ImGui.EndDisabled();
        ImGui.EndDisabled();
        ImGui.Unindent();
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
}
