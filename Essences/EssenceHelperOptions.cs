using SimpleClickIt.Mechanics;
using SimpleClickIt.UI;

namespace SimpleClickIt.Essences;

/// <summary>Turns the EssenceHelper bridge on and off, among the options of the Essences mechanic.</summary>
internal sealed class EssenceHelperOptions(SimpleClickItSettings settings, EssenceHelperBridge bridge) : IMechanicOptions
{
    private static readonly CurrencyTexts Advised = new("Currency to use when EssenceHelper says so",
        "EssenceHelper decides which of these to use, and when. An essence that needs one that is not ticked is left to you.\n\n"
            + "This needs the Currency Quick UI option of the game, under Options > UI.",
        CanLeaveWithout: false, "With the EssenceHelper bridge on, an essence is always left alone while you have none of the currency that EssenceHelper wants to use.");

    public void Draw(Mechanic mechanic)
    {
        if (mechanic.Kind != MechanicKind.Essences)
            return;
        bool isOn = settings.UseEssenceHelperBridge.Value;
        // It can always be turned off.
        ImGui.BeginDisabled(!bridge.IsAvailable && !isOn);
        Widgets.Checkbox("Use EssenceHelper Bridge", isOn, value => settings.UseEssenceHelperBridge.Value = value,
            "Follows EssenceHelper's advice on when to use the currency that is ticked under Edit, and when to release the monster. Without it, all of the ticked currency is always used first.");
        ImGui.EndDisabled();
        if (!isOn && UsesVaalOrbs(mechanic))
            Widgets.Text("While this is off, a Vaal Orb is used on every essence, because it is ticked under Edit.", Widgets.ErrorColor);
        if (bridge.IsAvailable)
            return;
        if (isOn)
            Widgets.Text("EssenceHelper is not running, or its version does not match. Essences are left alone until it is back, or until you turn this off.", Widgets.ErrorColor);
        else
            Widgets.Text("Requires EssenceHelper to be enabled and running.", Widgets.NoteColor);
    }

    public CurrencyTexts? TextsFor(Mechanic mechanic) => bridge.Advises(mechanic) ? Advised : null;

    /// <summary>The default entry has a Vaal Orb ticked, which is meant for when EssenceHelper decides.</summary>
    public void Reset() => settings.UseEssenceHelperBridge.Value = true;

    internal static bool UsesVaalOrbs(Mechanic mechanic)
        => mechanic.Entries.Exists(entry => entry.Enabled && entry.UseCurrency?.Contains(LabelCurrency.Vaal) == true);
}
