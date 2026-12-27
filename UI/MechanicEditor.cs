using System.Runtime.CompilerServices;
using SimpleClickIt.Clicking;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

/// <summary>Edits the name of a mechanic and everything that it clicks.</summary>
internal sealed class MechanicEditor(GameController gameController, MechanicStore store, TargetFinder finder)
{
    private const int MostOnScreen = 20;
    private const float ObjectRange = 60;

    private static readonly string[] Rarities = ["Normal", "Magic", "Rare", "Unique"];
    private static readonly string[] EntityTypes = ["", .. Enum.GetNames<EntityType>().Order()];
    private static readonly (ClickOn Value, string Name)[] ClickOns =
        [(ClickOn.Label, "Label"), (ClickOn.LabelPart, "Part of the label"), (ClickOn.Object, "The object itself, which has no label")];

    private Mechanic? _mechanic;
    private MechanicEntry? _opened;
    private Action? _change;

    public bool IsOpen => _mechanic != null;

    public void Edit(Mechanic mechanic) => _mechanic = mechanic;

    public void Close() => _mechanic = null;

    public void Draw()
    {
        Mechanic mechanic = _mechanic!;
        string id = $"{mechanic.Id}/edit";
        if (ImGui.Button("Back"))
            _change = Close;
        ImGui.SameLine();
        if (Widgets.ConfirmButton("Delete Mechanic", id, $"Delete \"{mechanic.Name}\" and its file?"))
        {
            _change = () =>
            {
                store.Delete(mechanic);
                Close();
            };
        }

        Widgets.TextField("Name", $"{id}/name", mechanic.Name, value => Set(() => mechanic.Name = string.IsNullOrWhiteSpace(value) ? mechanic.Name : value.Trim()));
        Widgets.TextField("Description", $"{id}/description", mechanic.Description, value => Set(() => mechanic.Description = Text(value)), "Shown as a hint on the mechanic. May be empty.");

        ImGui.Spacing();
        if (ImGui.Button("Add Entry"))
            Add(new MechanicEntry { Name = "New Entry" });
        Widgets.Tip("Something to click in this mechanic. Entries with the same section are listed together.");
        DrawOnScreen();

        foreach (IGrouping<string, MechanicEntry> section in mechanic.Entries.GroupBy(entry => entry.SectionName))
        {
            ImGui.SeparatorText(section.Key);
            foreach (MechanicEntry entry in section)
                DrawEntry(mechanic, entry);
        }

        _change?.Invoke();
        _change = null;
    }

    /// <summary>Lists what is around right now, as the easiest way to find the path of something new.</summary>
    private void DrawOnScreen()
    {
        if (!ImGui.CollapsingHeader("Add from what is on screen"))
            return;
        ImGui.Indent();
        List<(string Name, string Path, string Id, ClickOn On)> found = [];
        try
        {
            foreach (LabelOnGround label in gameController.IngameState.IngameUi.ItemsOnGroundLabelsVisible.OrderBy(label => label.ItemOnGround?.DistancePlayer ?? float.MaxValue).Take(MostOnScreen))
            {
                if (label.ItemOnGround is not { IsValid: true } entity)
                    continue;
                Entity thing = entity.GetComponent<WorldItem>()?.ItemEntity ?? entity;
                string name = thing.GetComponent<Base>()?.Name is { Length: > 0 } baseName ? baseName : entity.RenderName ?? "";
                if (!string.IsNullOrEmpty(thing.Path))
                    found.Add((name, thing.Path, entity.Id.ToString(), ClickOn.Label));
            }
            HashSet<string> labelled = [.. found.Select(thing => thing.Id)];
            foreach (Entity entity in gameController.EntityListWrapper.OnlyValidEntities
                         .Where(entity => entity.DistancePlayer <= ObjectRange && entity.Type is not (EntityType.Monster or EntityType.Player or EntityType.WorldItem)
                             && entity.IsTargetable && !string.IsNullOrEmpty(entity.Path))
                         .OrderBy(entity => entity.DistancePlayer).Take(MostOnScreen))
            {
                if (!labelled.Contains(entity.Id.ToString()))
                    found.Add((entity.RenderName ?? "", entity.Path, entity.Id.ToString(), ClickOn.Object));
            }
        }
        catch (Exception)
        {
            // Labels can go away while they are read. The next frame reads them again.
        }

        if (found.Count == 0)
            Widgets.Text("Nothing is close enough.", Widgets.NoteColor);
        else if (ImGui.BeginTable("OnScreen", 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
        {
            foreach ((string name, string path, string id, ClickOn on) in found)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                if (ImGui.SmallButton($"Add##{id}"))
                    Add(new MechanicEntry { Name = name.Length > 0 ? name : path[(path.LastIndexOf('/') + 1)..], Paths = [path], ClickOn = on });
                ImGui.TableNextColumn();
                if (name.Length > 0)
                    Widgets.CopyText(name, $"{id}Name", "Click to copy the name");
                ImGui.TableNextColumn();
                Widgets.CopyText(path, $"{id}Path", "Click to copy the path");
                ImGui.TableNextColumn();
                if (on == ClickOn.Object)
                    ImGui.TextUnformatted("(no label)");
            }
            ImGui.EndTable();
        }
        ImGui.Unindent();
    }

    private void DrawEntry(Mechanic mechanic, MechanicEntry entry)
    {
        string id = $"{mechanic.Id}/{RuntimeHelpers.GetHashCode(entry)}";
        ImGui.PushID(id);
        if (entry == _opened)
        {
            ImGui.SetNextItemOpen(true);
            _opened = null;
        }
        if (ImGui.TreeNode($"{(entry.Name.Length > 0 ? entry.Name : "(no name)")}{(entry.Enabled ? "" : "  (off)")}###Entry"))
        {
            DrawFields(mechanic, entry, id);
            ImGui.TreePop();
        }
        ImGui.PopID();
    }

    private void DrawFields(Mechanic mechanic, MechanicEntry entry, string id)
    {
        Check("Click This", entry.Enabled, value => entry.Enabled = value);
        Field("Name", entry.Name, value => entry.Name = value.Trim());
        Field("Description", entry.Description, value => entry.Description = Text(value), "Shown as a hint on the entry. May be empty.");
        Field("Section", entry.Section, value => entry.Section = Text(value), $"Heading that the entry is listed under, such as Act 1. Without one it is listed under {MechanicEntry.DefaultSection}.");

        ImGui.SeparatorText("What to look for");
        Widgets.Text("Everything that is filled in has to match.", Widgets.NoteColor);
        Field("Paths", string.Join('\n', entry.Paths), value => entry.Paths = [.. value.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)],
            "Metadata paths, one per line. One matching line is enough, and a part of the path will do.\n\nJoin parts with & to require all of them. Start a part with ^ if the path has to start there, and end it with $ if the path has to end there. Put ! in front to exclude it.\n\nExample: Chests & Abyss & !Final",
            Math.Clamp(entry.Paths.Count + 1, 3, 10));
        Field("Item Filter", entry.ItemFilter, value => entry.ItemFilter = Text(value),
            "An ItemFilterLibrary query, for items only.\n\nExample: Rarity == ItemRarity.Rare && ItemLevel >= 75", 3);
        Error(entry.ItemFilter);
        Field("Item Filter File", entry.ItemFilterFile, value => entry.ItemFilterFile = Text(value), "Name of an .ifl file in the filters folder, for items only.");
        ImGui.SameLine();
        if (ImGui.SmallButton("Open Folder"))
            MechanicsTab.OpenFolder(finder.FiltersFolder);
        ImGui.SameLine();
        if (ImGui.SmallButton("Reload"))
            finder.ReloadFilters();
        Error(entry.ItemFilterFile);

        foreach (string rarity in Rarities)
        {
            bool on = entry.Rarity?.Contains(rarity, StringComparer.OrdinalIgnoreCase) == true;
            if (ImGui.Checkbox(rarity, ref on))
            {
                List<string> chosen = [.. Rarities.Where(other => other == rarity ? on : entry.Rarity?.Contains(other, StringComparer.OrdinalIgnoreCase) == true)];
                Set(() => entry.Rarity = chosen.Count > 0 ? chosen : null);
            }
            ImGui.SameLine();
        }
        ImGui.TextUnformatted("Rarity");
        Widgets.Tip("With none ticked, any rarity will do.");

        if (ImGui.TreeNode("More conditions"))
        {
            Combo("Entity Type", entry.EntityType ?? "", EntityTypes, value => entry.EntityType = Text(value));
            Field("Component", entry.Component, value => entry.Component = Text(value), "Name of a component that it must have, such as Shrine.");
            Field("Label Text", entry.LabelText, value => entry.LabelText = Text(value), "Text that must be on its label.");
            Field("Name in the Game", entry.GameName, value => entry.GameName = Text(value), "Part of what the game calls it. For items this is the base type.");
            Number("Lowest Area Level", entry.MinAreaLevel ?? 0, value => entry.MinAreaLevel = value > 0 ? value : null, "0 for no limit.");
            Number("Highest Area Level", entry.MaxAreaLevel ?? 0, value => entry.MaxAreaLevel = value > 0 ? value : null, "0 for no limit.");
            Check("Only When Unblocked", entry.OnlyWhenUnblocked, value => entry.OnlyWhenUnblocked = value, "Leaves it alone until its encounter lets you use it.");
            ImGui.TreePop();
        }

        if (ImGui.TreeNode("How to click"))
        {
            Combo("Click On", ClickOns.First(option => option.Value == entry.ClickOn).Name, [.. ClickOns.Select(option => option.Name)],
                value => entry.ClickOn = ClickOns.First(option => option.Name == value).Value);
            if (entry.ClickOn == ClickOn.LabelPart)
                Field("Part", entry.LabelPart, value => entry.LabelPart = Text(value), "Child indexes that lead from the label to the element to click, as DevTree shows them. Example: 2,0");
            Check("Only When Nothing Else Matches", entry.Fallback, value => entry.Fallback = value,
                "Used for what no other entry of any mechanic matches, whether that one is on or off.");
            Check("Block Others While Off", entry.BlockWhenOff, value => entry.BlockWhenOff = value,
                "While this entry is off, other entries do not click what it matches either. Entries with an item filter still do.");
            Check("Let Drops Land First", entry.WaitForDrops, value => entry.WaitForDrops = value, "After opening it, items are left alone until no new ones appear.");
            Number("Wait Before Clicking Again in Lazy Mode (s)", entry.LazyReclickSeconds, value => entry.LazyReclickSeconds = Math.Clamp(value, 0, 600),
                "For things that stay after a click, such as levers. 0 for no wait.");
            ImGui.TreePop();
        }

        if (!entry.HasCondition)
            Widgets.Text("Nothing is filled in to look for, so this entry does not match anything.", Widgets.ErrorColor);
        if (ImGui.Button("Copy"))
        {
            MechanicEntry copy = JsonConvert.DeserializeObject<MechanicEntry>(JsonConvert.SerializeObject(entry))!;
            copy.Name += " (copy)";
            Add(copy);
        }
        ImGui.SameLine();
        if (Widgets.ConfirmButton("Delete Entry", $"{id}/delete", $"Delete \"{entry.Name}\"?"))
            Set(() => mechanic.Entries.Remove(entry));
        ImGui.Spacing();

        void Field(string label, string? value, Action<string> set, string? tip = null, int lines = 1)
            => Widgets.TextField(label, $"{id}/{label}", value, text => Set(() => set(text)), tip, lines: lines);

        void Check(string label, bool value, Action<bool> set, string? tip = null) => Widgets.Checkbox(label, value, on => Set(() => set(on)), tip);

        void Number(string label, int value, Action<int> set, string tip)
        {
            ImGui.SetNextItemWidth(120f);
            if (ImGui.InputInt(label, ref value))
                Set(() => set(Math.Max(0, value)));
            Widgets.Tip(tip);
        }

        void Combo(string label, string value, string[] options, Action<string> set)
        {
            ImGui.SetNextItemWidth(300f);
            if (!ImGui.BeginCombo(label, value.Length > 0 ? value : "Any"))
                return;
            foreach (string option in options)
            {
                if (ImGui.Selectable($"{(option.Length > 0 ? option : "Any")}##{option}", option == value))
                    Set(() => set(option));
            }
            ImGui.EndCombo();
        }
    }

    private void Error(string? source)
    {
        if (source != null && finder.FilterErrors.TryGetValue(source, out string? error))
            Widgets.Text(error, Widgets.ErrorColor);
    }

    private void Add(MechanicEntry entry)
    {
        _opened = entry;
        Set(() => _mechanic!.Entries.Add(entry));
    }

    /// <summary>Changes are made once everything is drawn, because they can move an entry to another section.</summary>
    private void Set(Action change)
    {
        Mechanic mechanic = _mechanic!;
        _change += () =>
        {
            change();
            store.MarkChanged(mechanic);
        };
    }

    private static string? Text(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
