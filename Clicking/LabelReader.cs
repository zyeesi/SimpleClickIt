using System.Text;

namespace SimpleClickIt.Clicking;

/// <summary>Where a kind of label is known to have its currency buttons.</summary>
internal enum LabelLayout { Other, Strongbox, Essence }

/// <summary>The currency buttons on a label.</summary>
/// <param name="Addresses">Of the buttons, and of the rows that hold them.</param>
/// <param name="Areas">Where the buttons are in the game window.</param>
internal sealed record LabelButtons(IReadOnlySet<long> Addresses, RectangleF[] Areas)
{
    public static readonly LabelButtons None = new(new HashSet<long>(), []);
}

/// <summary>Reads the parts of labels that have more than a name: its text and its currency buttons.</summary>
internal static class LabelReader
{
    /// <summary>The child of an essence's label that holds its currency buttons.</summary>
    private const int EssenceButtonRow = 2;

    private const int MostElements = 48;
    private const int DeepestText = 6;
    private const int HoverParents = 6;

    /// <summary>Every visible line of a label, each between line breaks, or null when there is none.</summary>
    public static string? ReadText(Element label)
    {
        int remaining = MostElements;
        StringBuilder text = new("\n");
        Read(label, 0);
        return text.Length > 1 ? text.ToString() : null;

        void Read(Element? element, int depth)
        {
            if (remaining-- <= 0 || element is not { Address: not 0, IsVisible: true })
                return;
            string? line = element.TextNoTags is { Length: > 0 } plain ? plain : element.GetText(512);
            if (!string.IsNullOrEmpty(line))
                text.Append(line.Replace("\r\n", "\n")).Append('\n');
            if (depth == DeepestText)
                return;
            for (int i = 0; i < Math.Min(element.ChildCount, MostElements) && remaining > 0; i++)
                Read(element.GetChildAtIndex(i), depth + 1);
        }
    }

    /// <summary>
    /// The currency buttons on a label, which a click to open must avoid. They are found by their icon, whatever the label belongs to.
    /// Those of strongboxes and essences are also found by where they are, in case an icon cannot be read.
    /// </summary>
    /// <param name="part">What will be clicked. A button that a mechanic names itself does not count.</param>
    public static LabelButtons Buttons(Element label, Element part, LabelLayout layout)
    {
        HashSet<long> wanted = [label.Address];
        Element? above = part;
        for (int i = 0; i < MostElements && above is { Address: not 0 } && wanted.Add(above.Address); i++)
            above = above.Parent;

        HashSet<long> addresses = [];
        List<RectangleF> areas = [];
        for (int row = 0; row < Math.Min(label.ChildCount, 3); row++)
        {
            if (!IsButtonRow(layout, row) || label.GetChildAtIndex(row) is not { Address: not 0 } section)
                continue;
            if (!wanted.Contains(section.Address))
                addresses.Add(section.Address);
            for (int i = 0; i < Math.Min(section.ChildCount, 16); i++)
            {
                // The buttons of an essence can be flagged invisible while they are drawn.
                if (section.GetChildAtIndex(i) is { Address: not 0 } button && (layout == LabelLayout.Essence || button.IsVisible))
                    Add(button);
            }
        }

        int remaining = MostElements;
        FindIcons(label, 0);
        return new LabelButtons(addresses, [.. areas]);

        void FindIcons(Element element, int depth)
        {
            if (remaining-- <= 0 || addresses.Contains(element.Address) || !element.IsVisible)
                return;
            bool isButton = IsCurrencyButton(element);
            if (isButton && !wanted.Contains(element.Address))
                Add(element);
            // What is inside of a button is part of it, also for one that a mechanic names.
            if (isButton && (!wanted.Contains(element.Address) || element.Address == part.Address && part.Address != label.Address) || depth == DeepestText)
                return;
            for (int i = 0; i < Math.Min(element.ChildCount, MostElements) && remaining > 0; i++)
            {
                if (element.GetChildAtIndex(i) is { Address: not 0 } child)
                    FindIcons(child, depth + 1);
            }
        }

        void Add(Element button)
        {
            if (wanted.Contains(button.Address) || !addresses.Add(button.Address))
                return;
            if (button.GetClientRect() is { Width: > 0, Height: > 0 } rect)
                areas.Add(rect);
        }
    }

    /// <summary>The icon is the button itself or its first child. With more than one icon in it, it is a row of buttons instead.</summary>
    private static bool IsCurrencyButton(Element element)
    {
        if (IsCurrencyIcon(element.TextureName))
            return true;
        if (element.ChildCount == 0 || !IsCurrencyIcon(element.GetChildAtIndex(0)?.TextureName))
            return false;
        for (int i = 1; i < Math.Min(element.ChildCount, MostElements); i++)
        {
            if (IsCurrencyIcon(element.GetChildAtIndex(i)?.TextureName))
                return false;
        }
        return true;
    }

    /// <summary>Whether a button shows this icon.</summary>
    /// <param name="icon">The end of its texture.</param>
    public static bool HasIcon(Element button, string icon)
        => button.TextureName?.EndsWith(icon, StringComparison.OrdinalIgnoreCase) == true
            || button.ChildCount > 0 && button.GetChildAtIndex(0)?.TextureName?.EndsWith(icon, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The currency buttons to choose from on a label. For essences also those that are flagged invisible.</summary>
    /// <param name="nested">First the ones that are most likely buttons, then the ones that are left.</param>
    public static List<Element> CurrencyButtons(Element label, LabelLayout layout, bool nested)
    {
        if (layout == LabelLayout.Essence)
            return EssenceButtons(label, nested);
        List<Element> buttons = [];
        int remaining = MostElements;
        if (nested)
            FindIcons(label, 0);
        else
        {
            for (int row = 0; row < Math.Min(label.ChildCount, 3); row++)
            {
                if (!IsButtonRow(layout, row) || label.GetChildAtIndex(row) is not { Address: not 0, IsVisible: true } section)
                    continue;
                for (int i = 0; i < Math.Min(section.ChildCount, 16); i++)
                {
                    if (section.GetChildAtIndex(i) is { Address: not 0, IsVisible: true } button)
                        buttons.Add(button);
                }
            }
        }
        return buttons;

        void FindIcons(Element element, int depth)
        {
            if (remaining-- <= 0 || !element.IsVisible)
                return;
            if (element.Address != label.Address && IsCurrencyButton(element))
            {
                buttons.Add(element);
                return;
            }
            for (int i = 0; depth < DeepestText && i < Math.Min(element.ChildCount, MostElements) && remaining > 0; i++)
            {
                if (element.GetChildAtIndex(i) is { Address: not 0 } child)
                    FindIcons(child, depth + 1);
            }
        }
    }

    private static bool IsButtonRow(LabelLayout layout, int row) => layout switch
    {
        LabelLayout.Strongbox => row is 1 or 2,
        LabelLayout.Essence => row == EssenceButtonRow,
        _ => false
    };

    /// <summary>Such as Art/2DItems/Currency/CurrencyAddModToRare.dds, the Exalted Orb.</summary>
    internal static bool IsCurrencyIcon(string? texture) => texture?.Contains("/Currency", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The textures on a label, for the reach log.</summary>
    public static List<string> Textures(Element label)
    {
        int remaining = MostElements;
        List<string> textures = [];
        Read(label, 0);
        return textures;

        void Read(Element element, int depth)
        {
            if (remaining-- <= 0)
                return;
            if (element.TextureName is { Length: > 0 } texture)
                textures.Add(texture);
            for (int i = 0; depth < DeepestText && i < Math.Min(element.ChildCount, MostElements) && remaining > 0; i++)
            {
                if (element.GetChildAtIndex(i) is { Address: not 0 } child)
                    Read(child, depth + 1);
            }
        }
    }

    /// <summary>Whether the hovered element belongs to the one to click, without being on a currency button.</summary>
    public static bool IsOver(Element? hovered, Element target, LabelButtons buttons)
    {
        for (int i = 0; i < HoverParents && hovered is { Address: not 0 }; i++, hovered = hovered.Parent)
        {
            if (hovered.Address == target.Address)
                return true;
            if (buttons.Addresses.Contains(hovered.Address))
                return false;
        }
        return false;
    }

    public static bool IsOver(Element? hovered, long address)
    {
        for (int i = 0; i < HoverParents && hovered is { Address: not 0 }; i++, hovered = hovered.Parent)
        {
            if (hovered.Address == address)
                return true;
        }
        return false;
    }

    /// <summary>The currency buttons of an essence. Some labels have them in the row itself and others in its first child.</summary>
    private static List<Element> EssenceButtons(Element label, bool nested)
    {
        Element? section = label.ChildCount > EssenceButtonRow ? label.GetChildAtIndex(EssenceButtonRow) : null;
        if (nested)
            section = section is { ChildCount: > 0 } ? section.GetChildAtIndex(0) : null;
        List<Element> buttons = [];
        for (int i = 0; i < Math.Min(section?.ChildCount ?? 0, 64); i++)
        {
            if (section!.GetChildAtIndex(i) is { Address: not 0 } button)
                buttons.Add(button);
        }
        return buttons;
    }

    /// <summary>The name of the currency on a button. It may only be there once the cursor is on the button.</summary>
    public static string? ButtonTitle(Element button)
        => button.Tooltip is { Address: not 0, ChildCount: > 0 } tooltip && tooltip.GetChildAtIndex(0) is { ChildCount: > 0 } body
            && body.GetChildAtIndex(0) is { } title
            ? title.TextNoTags is { Length: > 0 } plain ? plain : title.Text is { Length: > 0 } raw ? raw : null
            : null;

    /// <summary>Follows child indexes such as "2,0" from a label to a part of it, which has to be visible.</summary>
    public static Element? Part(Element label, string? path)
    {
        Element? part = label;
        foreach (string step in (path ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(step, out int index) || index < 0 || part.ChildCount <= index)
                return null;
            part = part.GetChildAtIndex(index);
            if (part is not { Address: not 0, IsValid: true, IsVisible: true })
                return null;
        }
        return part;
    }
}
