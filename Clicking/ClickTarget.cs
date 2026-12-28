using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Where a label is in the game window, and the address of its element.</summary>
internal readonly record struct LabelArea(long Address, RectangleF Rect)
{
    /// <summary>
    /// The labels that overlap an area, without the one that the area is part of. The game does not tell which label is on top,
    /// so all of them count as covering it.
    /// </summary>
    public static RectangleF[] Over(RectangleF area, IEnumerable<LabelArea> labels, long own)
        => [.. labels.Where(label => label.Address != own && label.Rect.Intersects(area)).Select(label => label.Rect)];
}

/// <summary>Something that a mechanic wants clicked.</summary>
/// <param name="Label">Null for an object that is clicked itself.</param>
/// <param name="Element">What to click: the label, or the part of it that the mechanic names.</param>
/// <param name="Rect">Where it is in the game window. An object gets a small square around its position.</param>
/// <param name="LabelAddress">The address of the label's element, or 0 without a label.</param>
/// <param name="Labels">Every label in view, its own included.</param>
/// <param name="Buttons">The currency buttons on its own label, which a click to open must avoid.</param>
internal sealed record ClickTarget(LabelOnGround? Label, Element? Element, Entity Entity, RectangleF Rect, long LabelAddress,
    IReadOnlyList<LabelArea> Labels, IReadOnlyList<RectangleF> Buttons, MechanicMatch Match, bool IsItem)
{
    public Mechanic Mechanic => Match.Mechanic;
    public MechanicEntry Entry => Match.Entry;

    private readonly uint _id = Entity.Id;
    private readonly long _address = Entity.Address;
    private readonly long _elementAddress = Element?.Address ?? 0;

    public uint Id => _id;

    /// <summary>The other labels that lie over an area, such as one of its buttons.</summary>
    public RectangleF[] LabelsOver(RectangleF area) => LabelArea.Over(area, Labels, LabelAddress);

    /// <summary>Whether it is still the same thing, still there, and still under the point.</summary>
    public bool IsStillAt(Vector2 point)
    {
        if (!IsSameEntity())
            return false;
        if (Label == null)
            return Entity.IsTargetable;
        return IsLabelVisible() && Element is { IsVisible: true } && Element.Address == _elementAddress && ClickPoint.Holds(Element.GetClientRect(), point);
    }

    public bool IsLabelVisible() => IsSameEntity() && Label is { IsVisible: true, Label: { IsValid: true, IsVisible: true } };

    private bool IsSameEntity() => Entity.IsValid && Entity.Id == _id && Entity.Address == _address
        && (Label == null || Label.ItemOnGround?.Address == _address);
}
