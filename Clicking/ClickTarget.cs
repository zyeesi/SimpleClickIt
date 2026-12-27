using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Something that a mechanic wants clicked.</summary>
/// <param name="Label">Null for an object that is clicked itself.</param>
/// <param name="Element">What to click: the label, or the part of it that the mechanic names.</param>
/// <param name="Rect">Where it is in the game window. An object gets a small square around its position.</param>
/// <param name="Covers">Rectangles over which a click would hit something else.</param>
internal sealed record ClickTarget(LabelOnGround? Label, Element? Element, Entity Entity, RectangleF Rect, IReadOnlyList<RectangleF> Covers,
    MechanicMatch Match, bool IsItem)
{
    public Mechanic Mechanic => Match.Mechanic;
    public MechanicEntry Entry => Match.Entry;

    private readonly uint _id = Entity.Id;
    private readonly long _address = Entity.Address;
    private readonly long _elementAddress = Element?.Address ?? 0;

    public uint Id => _id;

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
