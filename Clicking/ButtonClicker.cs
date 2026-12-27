using System.Diagnostics;

namespace SimpleClickIt.Clicking;

/// <summary>Clicks the currency buttons on the labels of essences, and only after reading what a button is for.</summary>
internal sealed class ButtonClicker(MouseDriver mouse, HudAreas hud, SimpleClickItSettings settings)
{
    private const int SearchMs = 1_000;

    /// <summary>Clicks the button that shows this icon, or else has this currency in its tooltip. Returns null once clicked, otherwise why not.</summary>
    public async SyncTask<string?> ClickByIcon(ClickTarget target, string icon, string currency, Func<bool> canClick)
    {
        Element? Find() => target.IsLabelVisible()
            ? LabelReader.EssenceButtons(target.Label!.Label, nested: true).Find(button => button.ChildCount > 0
                && button.GetChildAtIndex(0)?.TextureName?.EndsWith(icon, StringComparison.OrdinalIgnoreCase) == true)
            : null;

        if (Find() is not { } found)
            return await ClickByTitle(target, currency, canClick) ? null : "button not found";
        if (PointOn(found) is not { } point)
            return "button is covered or off screen";

        long address = found.Address;
        bool wasOver = false;
        bool clicked = await mouse.Click(point,
            isOver: () => wasOver = LabelReader.IsOver(mouse.Hovered, address),
            canClick: () => canClick() && Find() is { } live && live.Address == address && ClickPoint.Holds(live.GetClientRect(), point)) == ClickResult.Clicked;
        return clicked ? null : wasOver ? "button or advice changed" : "cursor did not reach the button";
    }

    private async SyncTask<bool> ClickByTitle(ClickTarget target, string currency, Func<bool> canClick)
    {
        Stopwatch search = Stopwatch.StartNew();
        foreach (bool nested in new[] { true, false })
        {
            if (await ClickByTitle(target, currency, nested, () => search.ElapsedMilliseconds < SearchMs && canClick()) is { } clicked)
                return clicked;
        }
        return false;
    }

    /// <summary>
    /// A tooltip can be empty until the cursor is on its button, so buttons that cannot be read are hovered one after the other.
    /// Null when there was no telling whether the button is among these.
    /// </summary>
    private async SyncTask<bool?> ClickByTitle(ClickTarget target, string currency, bool nested, Func<bool> canClick)
    {
        bool IsWanted(string? title) => string.Equals(title, currency, StringComparison.OrdinalIgnoreCase);

        List<Element> buttons = VisibleButtons(target, nested);
        Element? known = buttons.Find(button => IsWanted(LabelReader.ButtonTitle(button)));
        if (known != null)
            buttons = [known, .. buttons.Where(button => button != known)];

        bool uncertain = false, sawTitle = false;
        foreach (Element button in buttons)
        {
            if (!canClick())
                return null;
            // The tooltip of a button does not change while it is shown, so one that names another currency can be passed over.
            if (button != known && LabelReader.ButtonTitle(button) != null)
            {
                sawTitle = true;
                continue;
            }

            if (PointOn(button) is not { } point)
            {
                if (button == known)
                    return false;
                uncertain = true;
                continue;
            }

            long address = button.Address;
            string? title = null;
            bool clicked = await mouse.Click(point,
                isOver: () => LabelReader.IsOver(mouse.Hovered, address) && (title = LabelReader.ButtonTitle(button)) != null,
                canClick: () => canClick() && (title == null || IsWanted(title))
                    && VisibleButtons(target, nested).Exists(live => live.Address == address && ClickPoint.Holds(live.GetClientRect(), point))) == ClickResult.Clicked;
            if (clicked)
                return true;
            // A button that should have worked must not be replaced with a different action.
            if (IsWanted(title) || button == known)
                return false;
            sawTitle |= title != null;
            uncertain |= title == null;
        }

        return uncertain || !sawTitle ? null : false;
    }

    private Vector2? PointOn(Element button)
        => ClickPoint.Pick(button.GetClientRect(), [], mouse: null, settings.RandomiseClickPosition.Value ? Random.Shared : null, hud.IsClickable);

    private static List<Element> VisibleButtons(ClickTarget target, bool nested)
        => target.IsLabelVisible() ? [.. LabelReader.EssenceButtons(target.Label!.Label, nested).Where(button => button.IsVisible)] : [];
}
