using System.Diagnostics;

namespace SimpleClickIt.Clicking;

/// <summary>Clicks the currency buttons on the labels of essences, and only after reading what a button is for.</summary>
internal sealed class ButtonClicker(MouseDriver mouse, ClickSpots spots)
{
    private const int SearchMs = 1_000;

    /// <summary>
    /// Whether the button is there, but with no spot that a click would reach: other labels or the game's own interface lie over it,
    /// or it is off screen.
    /// </summary>
    public bool IsCovered(ClickTarget target, string icon, string currency)
        => (FindByIcon(target, icon) ?? VisibleButtons(target, nested: true).Concat(VisibleButtons(target, nested: false))
            .FirstOrDefault(button => IsTitle(LabelReader.ButtonTitle(button), currency))) is { } button && PointOn(target, button) == null;

    /// <summary>Clicks the button that shows this icon, or else has this currency in its tooltip.</summary>
    /// <returns>With what the problem was in case of <see cref="ClickResult.NotHovered"/>.</returns>
    public async SyncTask<(ClickResult Result, string Problem)> ClickByIcon(ClickTarget target, string icon, string currency, Func<bool> canClick)
    {
        if (FindByIcon(target, icon) is not { } found)
            return (await ClickByTitle(target, currency, canClick), "button not found");
        if (PointOn(target, found) is not { } point)
            return (ClickResult.NotHovered, "button is covered or off screen");

        long address = found.Address;
        ClickResult result = await mouse.Click(point,
            isOver: () => LabelReader.IsOver(mouse.Hovered, address),
            canClick: () => canClick() && FindByIcon(target, icon) is { } live && live.Address == address && ClickPoint.Holds(live.GetClientRect(), point));
        return (result, "cursor did not reach the button");
    }

    private async SyncTask<ClickResult> ClickByTitle(ClickTarget target, string currency, Func<bool> canClick)
    {
        Stopwatch search = Stopwatch.StartNew();
        foreach (bool nested in new[] { true, false })
        {
            if (await ClickByTitle(target, currency, nested, () => search.ElapsedMilliseconds < SearchMs, canClick) is { } result)
                return result;
        }
        return ClickResult.NotHovered;
    }

    /// <summary>
    /// A tooltip can be empty until the cursor is on its button, so buttons that cannot be read are hovered one after the other.
    /// Null when there was no telling whether the button is among these.
    /// </summary>
    private async SyncTask<ClickResult?> ClickByTitle(ClickTarget target, string currency, bool nested, Func<bool> hasTime, Func<bool> canClick)
    {
        bool IsWanted(string? title) => IsTitle(title, currency);

        List<Element> buttons = VisibleButtons(target, nested);
        Element? known = buttons.Find(button => IsWanted(LabelReader.ButtonTitle(button)));
        if (known != null)
            buttons = [known, .. buttons.Where(button => button != known)];

        bool uncertain = false, sawTitle = false;
        foreach (Element button in buttons)
        {
            if (!canClick())
                return ClickResult.Cancelled;
            if (!hasTime())
                return null;
            // The tooltip of a button does not change while it is shown, so one that names another currency can be passed over.
            if (button != known && LabelReader.ButtonTitle(button) != null)
            {
                sawTitle = true;
                continue;
            }

            if (PointOn(target, button) is not { } point)
            {
                if (button == known)
                    return ClickResult.NotHovered;
                uncertain = true;
                continue;
            }

            long address = button.Address;
            string? title = null;
            ClickResult result = await mouse.Click(point,
                isOver: () => LabelReader.IsOver(mouse.Hovered, address) && (title = LabelReader.ButtonTitle(button)) != null,
                canClick: () => hasTime() && canClick() && (title == null || IsWanted(title))
                    && VisibleButtons(target, nested).Exists(live => live.Address == address && ClickPoint.Holds(live.GetClientRect(), point)));
            // Running out of time is a miss, not something that the player did.
            if (result == ClickResult.Cancelled && !hasTime())
                return ClickResult.NotHovered;
            // A button that should have worked must not be replaced with a different action, and a player who moves the mouse must not be fought.
            if (result == ClickResult.Clicked || IsWanted(title) || button == known || result == ClickResult.Cancelled && title == null)
                return result;
            sawTitle |= title != null;
            uncertain |= title == null;
        }

        return uncertain || !sawTitle ? null : ClickResult.NotHovered;
    }

    private static bool IsTitle(string? title, string currency) => string.Equals(title, currency, StringComparison.OrdinalIgnoreCase);

    private static Element? FindByIcon(ClickTarget target, string icon)
        => target.IsLabelVisible()
            ? LabelReader.EssenceButtons(target.Label!.Label, nested: true).Find(button => button.ChildCount > 0
                && button.GetChildAtIndex(0)?.TextureName?.EndsWith(icon, StringComparison.OrdinalIgnoreCase) == true)
            : null;

    private Vector2? PointOn(ClickTarget target, Element button)
    {
        RectangleF rect = button.GetClientRect();
        return spots.Pick(rect, target.LabelsOver(rect));
    }

    private static List<Element> VisibleButtons(ClickTarget target, bool nested)
        => target.IsLabelVisible() ? [.. LabelReader.EssenceButtons(target.Label!.Label, nested).Where(button => button.IsVisible)] : [];
}
