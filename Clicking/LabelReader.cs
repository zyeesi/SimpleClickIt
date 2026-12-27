using System.Text;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Reads the parts of labels that have more than a name: its text and the currency buttons of strongboxes and essences.</summary>
internal static class LabelReader
{
    /// <summary>The child of an essence's label that holds its currency buttons.</summary>
    private const int EssenceButtonRow = 2;

    private const int MostElements = 48;
    private const int DeepestText = 6;
    private const int HoverParents = 6;

    private static bool IsButtonRow(MechanicKind kind, int row) => kind switch
    {
        MechanicKind.Strongboxes => row is 1 or 2,
        MechanicKind.Essences => row == EssenceButtonRow,
        _ => false
    };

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

    /// <summary>The areas of a label that hold currency buttons, which a click to open must avoid.</summary>
    public static IEnumerable<RectangleF> ButtonAreas(Element label, MechanicKind kind)
    {
        for (int row = 0; row < Math.Min(label.ChildCount, 3); row++)
        {
            if (!IsButtonRow(kind, row) || label.GetChildAtIndex(row) is not { Address: not 0 } section)
                continue;
            for (int i = 0; i < Math.Min(section.ChildCount, 16); i++)
            {
                // The buttons of an essence can be flagged invisible while they are drawn.
                if (section.GetChildAtIndex(i) is { Address: not 0 } button && (kind == MechanicKind.Essences || button.IsVisible)
                    && button.GetClientRect() is { Width: > 0, Height: > 0 } rect)
                    yield return rect;
            }
        }
    }

    /// <summary>Whether the hovered element belongs to the one to click, without being on one of its currency buttons.</summary>
    public static bool IsOver(Element? hovered, Element target, MechanicKind kind)
    {
        long[] buttonRows = kind == MechanicKind.Normal ? []
            : [.. Enumerable.Range(0, (int)Math.Min(target.ChildCount, 3)).Where(row => IsButtonRow(kind, row)).Select(row => target.GetChildAtIndex(row)?.Address ?? 0)];
        for (int i = 0; i < HoverParents && hovered is { Address: not 0 }; i++, hovered = hovered.Parent)
        {
            if (hovered.Address == target.Address)
                return true;
            if (Array.IndexOf(buttonRows, hovered.Address) >= 0)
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
    public static List<Element> EssenceButtons(Element label, bool nested)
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
