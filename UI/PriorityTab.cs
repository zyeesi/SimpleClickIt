using SimpleClickIt.Mechanics;

namespace SimpleClickIt.UI;

/// <summary>The click order of the mechanics, whichever there are.</summary>
internal sealed class PriorityTab(SimpleClickItSettings settings, MechanicStore store)
{
    private static readonly Vector4 First = new(0.2f, 0.6f, 0.2f, 0.35f);
    private static readonly Vector4 Last = new(0.6f, 0.2f, 0.2f, 0.35f);

    private string _search = "";
    private Mechanic? _expanded;

    public void Draw()
    {
        Widgets.Search("PrioritySearch", ref _search);
        ImGui.SameLine();
        if (Widgets.ConfirmButton("Reset Defaults", "PriorityReset", "Put the priority list back to its default order?"))
            store.ResetPriorities();
        Widgets.Text("The top row comes first. Click a row for its Ignore Distance option.", Widgets.HelpColor);
        Widgets.Slider("Priority Distance Penalty", settings.MechanicPriorityDistancePenalty,
            "Each place down the list counts as this much extra distance from your character. With 0 only the distance matters, with 100 almost only the order.");

        float width = Math.Clamp(ImGui.GetContentRegionAvail().X, 160f, 700f);
        if (!ImGui.BeginTable("PriorityTable", 1, ImGuiTableFlags.Borders | ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.NoHostExtendX))
            return;
        ImGui.TableSetupColumn("Mechanics", ImGuiTableColumnFlags.WidthFixed, width);
        ImGui.TableHeadersRow();
        (Mechanic, Mechanic)? swap = null;
        List<Mechanic> mechanics = store.Mechanics;
        for (int i = 0; i < mechanics.Count; i++)
        {
            Mechanic mechanic = mechanics[i];
            if (!Widgets.Matches(_search, mechanic.Name))
                continue;
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(Vector4.Lerp(First, Last, mechanics.Count > 1 ? i / (mechanics.Count - 1f) : 0)));
            if (Arrow(ImGuiDir.Up, mechanic, _search.Length == 0 && i > 0))
                swap = (mechanics[i - 1], mechanic);
            ImGui.SameLine();
            if (Arrow(ImGuiDir.Down, mechanic, _search.Length == 0 && i < mechanics.Count - 1))
                swap = (mechanic, mechanics[i + 1]);
            ImGui.SameLine();
            if (ImGui.Selectable($"{mechanic.Name}{(mechanic.IgnoreDistance ? $"  (ignores distance within {mechanic.IgnoreDistanceWithin})" : "")}##Priority{mechanic.Id}", mechanic == _expanded))
                _expanded = mechanic == _expanded ? null : mechanic;
            if (mechanic == _expanded)
                DrawOptions(mechanic);
        }
        ImGui.EndTable();
        if (swap is { } pair)
            store.SwapPriority(pair.Item1, pair.Item2);
    }

    private void DrawOptions(Mechanic mechanic)
    {
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(0);
        ImGui.Indent();
        Widgets.Checkbox($"Ignore Distance##Ignore{mechanic.Id}", mechanic.IgnoreDistance, value =>
        {
            mechanic.IgnoreDistance = value;
            store.MarkChanged(mechanic);
        }, "Comes before everything below it on the list, however far away it is.");
        if (mechanic.IgnoreDistance)
        {
            int within = mechanic.IgnoreDistanceWithin;
            ImGui.SetNextItemWidth(300f);
            if (ImGui.SliderInt($"Within##Within{mechanic.Id}", ref within, 10, 500))
            {
                mechanic.IgnoreDistanceWithin = Math.Clamp(within, 10, 500);
                store.MarkChanged(mechanic);
            }
            Widgets.Tip("Distance only stops mattering this close to your character.");
        }
        ImGui.Unindent();
    }

    private static bool Arrow(ImGuiDir direction, Mechanic mechanic, bool enabled)
    {
        if (!enabled)
            ImGui.BeginDisabled();
        bool clicked = ImGui.ArrowButton($"{direction}{mechanic.Id}", direction);
        if (!enabled)
            ImGui.EndDisabled();
        return clicked;
    }
}
