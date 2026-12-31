using System.Diagnostics;

namespace SimpleClickIt.Clicking;

/// <summary>Clicks the currency buttons on labels, and only after reading what a button is for.</summary>
internal sealed class ButtonClicker(MouseDriver mouse, ClickSpots spots)
{
    private const int SearchMs = 1_000;

    /// <summary>
    /// Whether the button is there, but with no spot that a click would reach: other labels or the game's own interface lie over it,
    /// or it is off screen.
    /// </summary>
    public bool IsCovered(ClickTarget target, string icon, string currency)
        => Find(target, icon, currency) is { } button && PointOn(target, button) == null;

    /// <summary>Whether the label has a button for this currency, covered or not.</summary>
    public bool HasButton(ClickTarget target, string icon, string currency) => Find(target, icon, currency) != null;

    /// <summary>Whether the label has any currency button.</summary>
    public bool HasButtons(ClickTarget target) => VisibleButtons(target, nested: true).Count > 0;

    /// <summary>Clicks the button that shows this icon, or else has this currency in its tooltip.</summary>
    /// <param name="problem">Why a click is no longer wanted, or null.</param>
    /// <returns>With what to tell the player in case of <see cref="ClickResult.NotHovered"/>.</returns>
    public async SyncTask<(ClickAttempt Attempt, string Problem)> ClickByIcon(ClickTarget target, string icon, string currency, Func<string?> problem)
    {
        if (FindByIcon(target, icon) is not { } found)
            return (await ClickByTitle(target, currency, problem), "button not found");
        if (PointOn(target, found) is not { } point)
            return (new ClickAttempt(ClickResult.NotHovered, Reason: "Button covered"), "button is covered or off screen");

        long address = found.Address;
        Element? Live() => FindByIcon(target, icon) is { } live && live.Address == address ? live : null;
        ClickAttempt attempt = await mouse.Click(point, () => AimAgain(target, Live()), () => LabelReader.IsOver(mouse.Hovered, address), problem, at => IsOn(Live(), at));
        return (attempt, "cursor did not reach the button");
    }

    private async SyncTask<ClickAttempt> ClickByTitle(ClickTarget target, string currency, Func<string?> problem)
    {
        Stopwatch search = Stopwatch.StartNew();
        foreach (bool nested in new[] { true, false })
        {
            if (await ClickByTitle(target, currency, nested, () => search.ElapsedMilliseconds < SearchMs, problem) is { } attempt)
                return attempt;
        }
        return new ClickAttempt(ClickResult.NotHovered, Reason: "Button not found");
    }

    /// <summary>
    /// A tooltip can be empty until the cursor is on its button, so buttons that cannot be read are hovered one after the other.
    /// Null when there was no telling whether the button is among these.
    /// </summary>
    private async SyncTask<ClickAttempt?> ClickByTitle(ClickTarget target, string currency, bool nested, Func<bool> hasTime, Func<string?> problem)
    {
        bool IsWanted(string? title) => IsTitle(title, currency);

        List<Element> buttons = VisibleButtons(target, nested);
        Element? known = buttons.Find(button => IsWanted(LabelReader.ButtonTitle(button)));
        if (known != null)
            buttons = [known, .. buttons.Where(button => button != known)];

        bool uncertain = false, sawTitle = false;
        foreach (Element button in buttons)
        {
            if (problem() is { } early)
                return new ClickAttempt(ClickResult.Cancelled, Reason: early);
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
                    return new ClickAttempt(ClickResult.NotHovered, Reason: "Button covered");
                uncertain = true;
                continue;
            }

            long address = button.Address;
            string? title = null;
            Element? Live() => VisibleButtons(target, nested).Find(live => live.Address == address);
            ClickAttempt attempt = await mouse.Click(point, () => AimAgain(target, Live()),
                isOver: () => LabelReader.IsOver(mouse.Hovered, address) && (title = LabelReader.ButtonTitle(button)) != null,
                problem: () => !hasTime() ? "Out of time" : problem() ?? (title == null || IsWanted(title) ? null : "Another currency"),
                isOn: at => IsOn(Live(), at));
            ClickResult result = attempt.Result;
            // Running out of time is a miss, not something that the player did.
            if (result == ClickResult.Cancelled && !hasTime())
                return attempt with { Result = ClickResult.NotHovered };
            // A button that should have worked must not be replaced with a different action, nor one that the cursor did not stay on.
            if (result == ClickResult.Clicked || IsWanted(title) || button == known || result == ClickResult.Cancelled && title == null)
                return attempt;
            sawTitle |= title != null;
            uncertain |= title == null;
        }

        return uncertain || !sawTitle ? null : new ClickAttempt(ClickResult.NotHovered, Reason: "Button not found");
    }

    private static bool IsTitle(string? title, string currency) => string.Equals(title, currency, StringComparison.OrdinalIgnoreCase);

    private static Element? Find(ClickTarget target, string icon, string currency)
        => FindByIcon(target, icon) ?? VisibleButtons(target, nested: true).Concat(VisibleButtons(target, nested: false))
            .FirstOrDefault(button => IsTitle(LabelReader.ButtonTitle(button), currency));

    private static Element? FindByIcon(ClickTarget target, string icon)
        => target.IsLabelVisible()
            ? LabelReader.CurrencyButtons(target.Label!.Label, target.Layout, nested: true).Find(button => LabelReader.HasIcon(button, icon))
            : null;

    /// <summary>Buttons are small, so it stays close to the middle, where the cursor is least likely to end up off it.</summary>
    private Vector2? PointOn(ClickTarget target, Element button)
    {
        RectangleF rect = button.GetClientRect();
        return spots.Pick(rect, target.LabelsOver(rect), rect.Center);
    }

    /// <summary>For when the cursor is off the button again.</summary>
    private Vector2? AimAgain(ClickTarget target, Element? button)
    {
        target.Labels.Refresh();
        return button == null ? null : PointOn(target, button);
    }

    private static bool IsOn(Element? button, Vector2 point) => button != null && ClickPoint.Holds(button.GetClientRect(), point);

    private static List<Element> VisibleButtons(ClickTarget target, bool nested)
        => target.IsLabelVisible() ? [.. LabelReader.CurrencyButtons(target.Label!.Label, target.Layout, nested).Where(button => button.IsVisible)] : [];
}
