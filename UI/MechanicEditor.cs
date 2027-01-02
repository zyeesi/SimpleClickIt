using System.Runtime.CompilerServices;
using SimpleClickIt.Clicking;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

/// <summary>Edits the name of a mechanic and everything that it clicks.</summary>
internal sealed class MechanicEditor(GameController gameController, SimpleClickItSettings settings, MechanicStore store, TargetFinder finder,
    IMechanicOptions options)
{
    private const int MostOnScreen = 20;
    private const float ObjectRange = 60;

    private static readonly string[] Rarities = ["Normal", "Magic", "Rare", "Unique"];
    private static readonly string[] EntityTypes = ["", .. Enum.GetNames<EntityType>().Order()];
    private static readonly (ClickOn Value, string Name)[] ClickOns =
        [(ClickOn.Label, "Label"), (ClickOn.LabelPart, "Part of the label"), (ClickOn.Object, "The object itself, which has no label")];

    private static readonly CurrencyTexts UsualCurrency = new("Currency to use first",
        "Always uses these before opening it, in this order, with the buttons on its label. One that cannot be used on it is passed over. "
            + "Something unidentified only takes a Scroll of Wisdom or a Vaal Orb.\n\nThis needs the Currency Quick UI option of the game, under Options > UI.",
        CanLeaveWithout: true, "When on, it is left alone and a warning is shown while you have none of a ticked currency that it needs. When off, it is opened without.");

    private Mechanic? _mechanic;
    private MechanicEntry? _opened;
    private Action? _change;
    private bool _isDrawing;

    public bool IsOpen => _mechanic != null;

    public void Edit(Mechanic mechanic) => _mechanic = mechanic;

    public void Close() => _mechanic = null;

    public void Draw()
    {
        _isDrawing = true;
        try
        {
            Draw(_mechanic!);
        }
        finally
        {
            _isDrawing = false;
        }
        (Action? change, _change) = (_change, null);
        change?.Invoke();
    }

    private void Draw(Mechanic mechanic)
    {
        string id = $"{mechanic.Id}/edit";
        if (ImGui.Button("Back"))
            _change += Close;
        ImGui.SameLine();
        if (Widgets.ConfirmButton("Delete Mechanic", id, $"Delete \"{mechanic.Name}\" and its file?"))
        {
            _change += () =>
            {
                store.Delete(mechanic);
                Close();
            };
        }

        Widgets.TextField("Name", $"{id}/name", mechanic.Name, value => Set(mechanic, () => mechanic.Name = string.IsNullOrWhiteSpace(value) ? mechanic.Name : value.Trim()));
        Widgets.TextField("Description", $"{id}/description", mechanic.Description, value => Set(mechanic, () => mechanic.Description = Text(value)), "Shown as a hint on the mechanic. May be empty.");
        DrawRange(mechanic);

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
    }

    private void DrawRange(Mechanic mechanic)
    {
        RangeNode<int> standard = settings.ClickRange;
        Widgets.Checkbox("Own Interact Range", mechanic.ClickRange != null, on => Set(mechanic, () => mechanic.ClickRange = on ? standard.Value : null));
        ImGui.SameLine();
        ImGui.BeginDisabled(mechanic.ClickRange == null);
        ImGui.SetNextItemWidth(200f);
        int range = mechanic.ClickRange ?? standard.Value;
        if (ImGui.SliderInt("##ClickRange", ref range, standard.Min, standard.Max))
            Set(mechanic, () => mechanic.ClickRange = Math.Clamp(range, standard.Min, standard.Max));
        ImGui.EndDisabled();
        Widgets.Tip("How close your character has to be to these to click them. When off, the Interact Range under Controls counts. Currency buttons go by the Currency Button Range there.");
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
        Error(entry.ItemFilter, isFile: false);
        Field("Item Filter File", entry.ItemFilterFile, value => entry.ItemFilterFile = Text(value), "Name of an .ifl file in the filters folder, for items only.");
        ImGui.SameLine();
        if (ImGui.SmallButton("Open Folder"))
            MechanicsTab.OpenFolder(finder.FiltersFolder);
        ImGui.SameLine();
        if (ImGui.SmallButton("Reload"))
            finder.ReloadFilters();
        Error(entry.ItemFilterFile, isFile: true);

        foreach (string rarity in Rarities)
        {
            bool on = entry.Rarity?.Contains(rarity, StringComparer.OrdinalIgnoreCase) == true;
            if (ImGui.Checkbox(rarity, ref on))
            {
                List<string> chosen = [.. Rarities.Where(other => other == rarity ? on : entry.Rarity?.Contains(other, StringComparer.OrdinalIgnoreCase) == true)];
                Set(mechanic, () => entry.Rarity = chosen.Count > 0 ? chosen : null);
            }
            ImGui.SameLine();
        }
        ImGui.TextUnformatted("Rarity");
        Widgets.Tip("With none ticked, any rarity will do.");

        DrawCurrency(mechanic, entry);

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
            Number("Wait Before Clicking Again (s)", entry.LazyReclickSeconds, value => entry.LazyReclickSeconds = Math.Clamp(value, 0, 600),
                "For things that stay after they were used, such as levers. The wait starts once your character has used it, so a click that did nothing is tried again as usual. 0 for no wait.");
            Check("Wait for Interaction to Finish", entry.WaitForInteraction, value => entry.WaitForInteraction = value,
                "Only clicks this once your character is done with the last thing, and clicks nothing else until your character is done with this. Without it, the next click does not wait, which is faster.\n\nCurrency buttons always wait for your character to be done.");
            Check("Bypass Monsters Nearby", entry.BypassMonsters, value => entry.BypassMonsters = value, "Clicks this even while monsters nearby pause clicking.");
            Check("Bypass Life, ES and Mana", entry.BypassVitals, value => entry.BypassVitals = value, "Clicks this even while low life, energy shield or mana pauses clicking.");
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
            Set(mechanic, () => mechanic.Entries.Remove(entry));
        ImGui.Spacing();

        void Field(string label, string? value, Action<string> set, string? tip = null, int lines = 1)
            => Widgets.TextField(label, $"{id}/{label}", value, text => Set(mechanic, () => set(text)), tip, lines: lines);

        void Check(string label, bool value, Action<bool> set, string? tip = null) => Widgets.Checkbox(label, value, on => Set(mechanic, () => set(on)), tip);

        void Number(string label, int value, Action<int> set, string tip)
        {
            ImGui.SetNextItemWidth(120f);
            if (ImGui.InputInt(label, ref value))
                Set(mechanic, () => set(Math.Max(0, value)));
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
                    Set(mechanic, () => set(option));
            }
            ImGui.EndCombo();
        }
    }

    private void DrawCurrency(Mechanic mechanic, MechanicEntry entry)
    {
        if (entry.ClickOn == ClickOn.Object || entry.HasItemFilter || entry.Paths.Exists(path => path.Contains("Items/", StringComparison.OrdinalIgnoreCase)))
            return;
        CurrencyTexts texts = options.TextsFor(mechanic) ?? UsualCurrency;
        ImGui.SeparatorText(texts.Title);
        foreach (LabelCurrency currency in Enum.GetValues<LabelCurrency>())
        {
            // The label of an essence only has buttons for the other two.
            if (mechanic.Kind == MechanicKind.Essences && currency is (LabelCurrency.Wisdom or LabelCurrency.Alchemy))
                continue;
            bool on = entry.UseCurrency?.Contains(currency) == true;
            if (ImGui.Checkbox($"{LabelCurrencyInfo.Of(currency).Name}{(currency == LabelCurrency.Exalted ? " (until full)" : "")}", ref on))
            {
                List<LabelCurrency> chosen = [.. Enum.GetValues<LabelCurrency>().Where(other => other == currency ? on : entry.UseCurrency?.Contains(other) == true)];
                Set(mechanic, () => entry.UseCurrency = chosen.Count > 0 ? chosen : null);
            }
            ImGui.SameLine();
        }
        ImGui.TextDisabled("(?)");
        Widgets.HoverTip(texts.Tip);
        ImGui.BeginDisabled(entry.UseCurrency == null || !texts.CanLeaveWithout);
        Widgets.Checkbox("Leave Alone Without the Currency", entry.LeaveWithoutCurrency, value => Set(mechanic, () => entry.LeaveWithoutCurrency = value));
        ImGui.EndDisabled();
        // Hints do not show on something that is disabled.
        Widgets.Tip(texts.LeaveTip);
    }

    private void Error(string? source, bool isFile)
    {
        if (finder.FilterError(source, isFile) is { } error)
            Widgets.Text(error, Widgets.ErrorColor);
    }

    private void Add(MechanicEntry entry)
    {
        _opened = entry;
        Mechanic mechanic = _mechanic!;
        Set(mechanic, () => mechanic.Entries.Add(entry));
    }

    /// <summary>
    /// Changes are made once everything is drawn, because they can move an entry to another section. Text can also come in later, when
    /// its field is no longer drawn. By then the mechanic may have been deleted or replaced.
    /// </summary>
    private void Set(Mechanic mechanic, Action change)
    {
        if (_isDrawing)
            _change += Apply;
        else
            Apply();

        void Apply()
        {
            if (!store.Mechanics.Contains(mechanic))
                return;
            change();
            store.MarkChanged(mechanic);
        }
    }

    private static string? Text(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
