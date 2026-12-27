using System.ComponentModel;
using System.Diagnostics;
using SimpleClickIt.Clicking;
using SimpleClickIt.Essences;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

/// <summary>
/// What to click, in two columns. A mechanic is in the Click column while any of its entries is on, and in the Don't Click column
/// while any is off. Opened, it is in both, and lists its entries by section below.
/// </summary>
internal sealed class MechanicsTab(GameController gameController, SimpleClickItSettings settings, MechanicStore store, TargetFinder finder,
    EssenceHelperBridge essences)
{
    private readonly MechanicEditor _editor = new(gameController, store, finder);
    private readonly ProfilePanel _profiles = new(store);
    private string _search = "";
    private Mechanic? _expanded;
    private bool _expandedInClick;

    // How many rows are above the opened mechanic. Kept while it is open, so that it does not jump when things are moved.
    private int? _rowsAbove;

    private readonly HashSet<(string MechanicId, string Section)> _closedSections = [];

    // What to follow of EssenceHelper's advice. Listed instead of the entries of Essences while its bridge is on.
    private readonly (MechanicEntry Row, ToggleNode Setting)[] _essenceHelperRows =
    [
        (new() { Name = "Exalt Monolith", Description = "Uses an Exalted Orb when EssenceHelper says so. When this is off, those essences are left to you.\n\nTo never get this advice, turn on Corrupt only in EssenceHelper." }, settings.EssenceHelperExalt),
        (new() { Name = "Vaal Monolith", Description = "Uses a Vaal Orb when EssenceHelper says so. When this is off, those essences are left to you." }, settings.EssenceHelperCorrupt),
        (new() { Name = "Release Monster", Description = "Releases the monster once EssenceHelper says no orb is worth using. When this is off, those essences are left to you." }, settings.EssenceHelperRelease)
    ];

    // Changes are made after the table is drawn, because they move rows from one column to the other.
    private Action? _change;

    public void Draw()
    {
        if (_profiles.Draw())
        {
            _editor.Close();
            _expanded = null;
        }
        if (ImGui.Button("Open Folder"))
            OpenFolder(store.MechanicsFolder);
        Widgets.Tip("Every mechanic is a file in this folder.");
        ImGui.SameLine();
        if (ImGui.Button("Reload Files"))
        {
            store.Load();
            finder.ReloadFilters();
            _editor.Close();
            _expanded = null;
        }
        Widgets.Tip("Reads the mechanics and item filters again, after you have changed the files yourself.");
        ImGui.SameLine();
        if (Widgets.ConfirmButton("Reset Defaults", "MechanicsReset", "Put every built-in mechanic back to how it was? Your own mechanics stay as they are."))
        {
            store.ResetToDefaults();
            if (settings.UseEssenceHelperBridge.Value)
                Array.ForEach(_essenceHelperRows, item => item.Setting.Value = true);
            _editor.Close();
            _expanded = null;
        }
        foreach (string problem in store.Problems)
            Widgets.Text(problem, Widgets.ErrorColor);
        ImGui.Separator();

        if (_editor.IsOpen)
        {
            _editor.Draw();
            return;
        }

        if (ImGui.Button("Add Mechanic"))
        {
            Mechanic added = store.Add("New Mechanic");
            Expand(added, true);
            _editor.Edit(added);
        }
        Widgets.Tip("Adds a group of your own to click to the list below.");
        ImGui.SameLine();
        string searched = _search;
        Widgets.Search("MechanicsSearch", ref _search);
        if (_search != searched)
        {
            _rowsAbove = null;
            _closedSections.Clear();
        }
        Widgets.Text("Click a row to open or close it. The arrows move something, or everything under it, to the other column.", Widgets.HelpColor);
        DrawTable();
        _change?.Invoke();
        _change = null;
    }

    public static void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception)
        {
            DebugWindow.LogError($"SimpleClickIt could not open {folder}: {e.Message}");
        }
    }

    private void DrawTable()
    {
        if (!ImGui.BeginTable("MechanicsTable", 2, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInnerV))
            return;
        ImGui.TableNextRow();
        Header(0, "Click", Widgets.ClickHeader);
        Header(1, "Don't Click", Widgets.DontClickHeader);

        List<Mechanic> shown = [.. store.Mechanics.Where(IsFound).OrderBy(mechanic => mechanic.Name, StringComparer.OrdinalIgnoreCase)];
        List<Mechanic> click = [.. shown.Where(mechanic => IsIn(mechanic, true))];
        List<Mechanic> dontClick = [.. shown.Where(mechanic => IsIn(mechanic, false))];
        if (_expanded == null || !shown.Contains(_expanded))
            DrawColumns(click, dontClick, 0);
        else
        {
            Mechanic open = _expanded;
            // It opens where it was in the column that it was clicked in.
            int above = _rowsAbove ??= (click.Contains(open) && (_expandedInClick || !dontClick.Contains(open)) ? click : dontClick).IndexOf(open);
            click.Remove(open);
            dontClick.Remove(open);
            DrawColumns([.. click.Take(above)], [.. dontClick.Take(above)], above);
            ImGui.TableNextRow();
            foreach (bool inClick in new[] { true, false })
            {
                ImGui.TableSetColumnIndex(inClick ? 0 : 1);
                DrawMechanic(open, inClick);
            }
            DrawOpened(open);
            DrawColumns([.. click.Skip(above)], [.. dontClick.Skip(above)], 0);
        }
        ImGui.EndTable();
    }

    private static void Header(int column, string text, Vector4 color)
    {
        ImGui.TableSetColumnIndex(column);
        ImGui.TableSetBgColor(ImGuiTableBgTarget.CellBg, ImGui.GetColorU32(color));
        ImGui.TextUnformatted(text);
    }

    /// <param name="minRows">Height to fill up to, for when fewer mechanics are left in both columns.</param>
    private void DrawColumns(List<Mechanic> click, List<Mechanic> dontClick, int minRows)
    {
        if (click.Count + dontClick.Count + minRows == 0)
            return;
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(0);
        click.ForEach(mechanic => DrawMechanic(mechanic, true));
        for (int row = click.Count; row < minRows; row++)
            ImGui.Dummy(new Vector2(1f, ImGui.GetFrameHeight()));
        ImGui.TableSetColumnIndex(1);
        dontClick.ForEach(mechanic => DrawMechanic(mechanic, false));
    }

    private void DrawMechanic(Mechanic mechanic, bool inClick)
    {
        bool open = mechanic == _expanded;
        Widgets.Bar(open ? Widgets.OpenMechanicBar : Widgets.MechanicBar, ImGui.GetStyle().CellPadding.X);
        // A search leaves out what it did not find, and that is not moved either.
        string moveTip = EntriesOf(mechanic).TrueForAll(entry => IsFound(mechanic, entry)) ? "Move entire mechanic" : "Move what the search found in this mechanic";
        (bool moved, bool clicked) = Widgets.TransferRow($"{mechanic.Name} [v]", $"{mechanic.Id}{inClick}", inClick, moveTip, mechanic.Description,
            canMove: EntriesOf(mechanic).Exists(entry => entry.Enabled == inClick && IsFound(mechanic, entry)));
        if (moved)
            Move(mechanic, EntriesOf(mechanic).Where(entry => IsFound(mechanic, entry)), !inClick);
        if (clicked)
            _change = () => Expand(open ? null : mechanic, inClick);
    }

    private void Expand(Mechanic? mechanic, bool inClick) => (_expanded, _expandedInClick, _rowsAbove) = (mechanic, inClick, null);

    private void DrawOpened(Mechanic mechanic)
    {
        List<MechanicEntry> entries = EntriesOf(mechanic);
        bool followsEssenceHelper = FollowsEssenceHelper(mechanic);
        ImGui.TableNextRow();
        // With all of it in Don't Click, its options are there as well.
        ImGui.TableSetColumnIndex(entries.Count > 0 && !entries.Exists(entry => entry.Enabled) ? 1 : 0);
        if (mechanic.Kind == MechanicKind.Essences)
            DrawEssenceHelperToggle();
        if (!followsEssenceHelper)
        {
            if (ImGui.Button($"Edit##{mechanic.Id}"))
                _change = () => _editor.Edit(mechanic);
            DrawOptions(mechanic);
        }
        if (entries.Count == 0)
            Widgets.Text("There is nothing in it yet. Use Edit to add something.", Widgets.NoteColor);

        foreach (IGrouping<string, MechanicEntry> section in entries.Where(entry => IsFound(mechanic, entry)).GroupBy(entry => entry.SectionName))
            DrawSection(mechanic, section.Key, [.. section]);
    }

    private void DrawEssenceHelperToggle()
    {
        ImGui.BeginDisabled(!essences.IsAvailable);
        Widgets.Checkbox("Use EssenceHelper Bridge", settings.UseEssenceHelperBridge.Value, value => _change = () =>
        {
            // The rows change with it, and can end up in other columns.
            settings.UseEssenceHelperBridge.Value = value;
            _rowsAbove = null;
        }, "Follows EssenceHelper's advice on when to use an Exalted Orb, use a Vaal Orb, or release the monster. Without it, essences are just opened.");
        ImGui.EndDisabled();
        if (!essences.IsAvailable)
            Widgets.Text("Requires EssenceHelper to be enabled and running.", Widgets.NoteColor);
    }

    private bool FollowsEssenceHelper(Mechanic mechanic) => mechanic.Kind == MechanicKind.Essences && settings.UseEssenceHelperBridge.Value;

    /// <summary>What is listed under a mechanic.</summary>
    private List<MechanicEntry> EntriesOf(Mechanic mechanic)
    {
        if (!FollowsEssenceHelper(mechanic))
            return mechanic.Entries;
        foreach ((MechanicEntry row, ToggleNode setting) in _essenceHelperRows)
            row.Enabled = setting.Value;
        return [.. _essenceHelperRows.Select(item => item.Row)];
    }

    private void DrawOptions(Mechanic mechanic)
    {
        if (mechanic.Entries.Exists(entry => entry.WaitForDrops))
        {
            Widgets.Toggle("Let Chest Drops Land First", settings.PauseAfterOpeningBasicChests,
                "After opening one of the chests that are set to it, items are left alone until no new ones appear, so that their labels no longer move.");
            if (settings.PauseAfterOpeningBasicChests.Value)
            {
                Widgets.Slider("At Least (ms)", settings.PauseAfterOpeningBasicChestsInitialDelayMs, "How long to wait after the chest has opened.");
                Widgets.Slider("Without New Items (ms)", settings.PauseAfterOpeningBasicChestsQuietWindowMs, "How long no new item must have appeared.");
            }
        }
    }

    private void DrawSection(Mechanic mechanic, string name, List<MechanicEntry> entries)
    {
        (string, string) key = (mechanic.Id, name);
        bool closed = _closedSections.Contains(key);
        int clickCount = entries.Count(entry => entry.Enabled);
        int dontClickCount = entries.Count - clickCount;
        string moveTip = entries.Count == EntriesOf(mechanic).Count(entry => entry.SectionName == name) ? "Move entire section" : "Move what the search found in this section";
        // Lines the name up with the text of the Edit button. In Don't Click it comes after the arrow.
        float textInset = ImGui.GetStyle().FramePadding.X;
        ImGui.TableNextRow();
        foreach (bool inClick in new[] { true, false })
        {
            ImGui.TableSetColumnIndex(inClick ? 0 : 1);
            Widgets.Bar(Widgets.SectionBar);
            if (inClick)
                ImGui.Indent(textInset);
            (bool moved, bool clicked) = Widgets.TransferRow($"{name} [v]", $"{mechanic.Id}/{name}{inClick}", inClick, moveTip, color: Vector4.One,
                canMove: (inClick ? clickCount : dontClickCount) > 0);
            if (inClick)
                ImGui.Unindent(textInset);
            if (moved)
                Move(mechanic, entries, !inClick);
            if (clicked)
                _change = () => _ = closed ? _closedSections.Remove(key) : _closedSections.Add(key);
        }
        if (closed)
            return;

        ImGui.TableNextRow();
        foreach (bool inClick in new[] { true, false })
        {
            ImGui.TableSetColumnIndex(inClick ? 0 : 1);
            Widgets.OutlineBelowBar(Widgets.SectionBar, Math.Max(clickCount, dontClickCount));
            ImGui.Indent();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Enabled == inClick)
                    DrawEntry(mechanic, entries[i], $"{mechanic.Id}/{name}/{i}", inClick);
            }
            ImGui.Unindent();
            // Room for the bottom of the outline.
            ImGui.Dummy(new Vector2(1f, Widgets.OutlineWidth));
        }
    }

    private void DrawEntry(Mechanic mechanic, MechanicEntry entry, string id, bool inClick)
    {
        if (Widgets.TransferRow(entry.Name, id, inClick, "Move only this", entry.Description, arrowInset: ImGui.GetStyle().IndentSpacing).Moved)
            Move(mechanic, [entry], !inClick);
    }

    private void Move(Mechanic mechanic, IEnumerable<MechanicEntry> entries, bool enabled)
    {
        List<MechanicEntry> moved = [.. entries];
        if (FollowsEssenceHelper(mechanic))
        {
            _change = () => Array.ForEach(_essenceHelperRows, item => item.Setting.Value = moved.Contains(item.Row) ? enabled : item.Setting.Value);
            return;
        }
        _change = () =>
        {
            moved.ForEach(entry => entry.Enabled = enabled);
            store.MarkChanged(mechanic);
        };
    }

    /// <summary>A mechanic without entries is listed in the Click column.</summary>
    private bool IsIn(Mechanic mechanic, bool click)
        => EntriesOf(mechanic).Count == 0 ? click : EntriesOf(mechanic).Exists(entry => entry.Enabled == click && IsFound(mechanic, entry));

    private bool IsFound(Mechanic mechanic) => Widgets.Matches(_search, mechanic.Name) || EntriesOf(mechanic).Exists(entry => IsFound(mechanic, entry));

    private bool IsFound(Mechanic mechanic, MechanicEntry entry) => Widgets.Matches(_search, mechanic.Name, entry.Name, entry.Section);
}
