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

/// <summary>Every label in view. Only read once something is about to be clicked, and again after <see cref="Refresh"/>.</summary>
internal sealed class LabelAreas(Func<LabelArea[]> read)
{
    private LabelArea[]? _areas;

    public LabelArea[] Value => _areas ??= read();

    /// <summary>Call this when they may have moved.</summary>
    public void Refresh() => _areas = null;
}

/// <summary>Something that a mechanic wants clicked.</summary>
/// <param name="Label">Null for an object that is clicked itself.</param>
/// <param name="Element">What to click: the label, or the part of it that the mechanic names.</param>
/// <param name="LabelAddress">The address of the label's element, or 0 without a label.</param>
/// <param name="Labels">Every label in view, its own included.</param>
/// <param name="ToScreen">From a position in the world to one in the game window.</param>
internal sealed record ClickTarget(LabelOnGround? Label, Element? Element, Entity Entity, long LabelAddress, LabelAreas Labels,
    Func<Vector3, Vector2> ToScreen, MechanicMatch Match, bool IsItem)
{
    /// <summary>Half the size of the square around an object that is clicked itself.</summary>
    private const float ObjectSize = 6f;

    /// <summary>How far an object may move on screen between aiming and clicking. Whether the cursor is on it is checked as well.</summary>
    private const float ObjectDrift = 30f;

    public Mechanic Mechanic => Match.Mechanic;
    public MechanicEntry Entry => Match.Entry;

    private readonly uint _id = Entity.Id;
    private readonly long _address = Entity.Address;
    private readonly long _elementAddress = Element?.Address ?? 0;

    public uint Id => _id;

    /// <summary>Aims at the middle of an object instead of at the ground where it stands.</summary>
    public bool AimsAtMiddle { get; init; }

    /// <summary>Where it is in the game window right now. An object gets a small square around the point to aim at.</summary>
    public RectangleF Area()
    {
        if (Element != null)
            return Element.GetClientRect();
        Vector2 at = ObjectPoint();
        return new RectangleF(at.X - ObjectSize, at.Y - ObjectSize, 2 * ObjectSize, 2 * ObjectSize);
    }

    /// <summary>The whole label with its buttons, whichever part of it is clicked, or the same as <see cref="Area"/> for an object.</summary>
    public RectangleF WholeArea() => Label?.Label is { } label ? label.GetClientRect() : Area();

    /// <summary>The currency buttons on its label.</summary>
    public LabelButtons Buttons()
    {
        if (IsItem || Label?.Label is not { } label || Element == null)
            return LabelButtons.None;
        return LabelReader.Buttons(label, Element, Layout);
    }

    public LabelLayout Layout => Mechanic.Kind == MechanicKind.Essences || Entity.Type == EntityType.Monolith ? LabelLayout.Essence
            : Mechanic.Kind == MechanicKind.Strongboxes || TargetFinder.IsStrongbox(Entity) ? LabelLayout.Strongbox : LabelLayout.Other;

    /// <summary>The other labels that lie over an area, such as one of its buttons.</summary>
    public RectangleF[] LabelsOver(RectangleF area) => LabelArea.Over(area, Labels.Value, LabelAddress);

    /// <summary>Whether it is still the same thing, and still there.</summary>
    public bool IsStillThere() => Label == null ? IsSameEntity() && Entity.IsTargetable
        : IsLabelVisible() && Element is { IsVisible: true } && Element.Address == _elementAddress;

    /// <summary>The same, and still under the point.</summary>
    public bool IsStillAt(Vector2 point) => IsStillThere()
        && (Label == null ? Vector2.Distance(ObjectPoint(), point) <= ObjectDrift : ClickPoint.Holds(Element!.GetClientRect(), point));

    public bool IsLabelVisible() => IsSameEntity() && Label is { IsVisible: true, Label: { IsValid: true, IsVisible: true } };

    private Vector2 ObjectPoint() => ToScreen(AimsAtMiddle ? Entity.BoundsCenterPos : Entity.Pos);

    private bool IsSameEntity() => Entity.IsValid && Entity.Id == _id && Entity.Address == _address
        && (Label == null || Label.ItemOnGround?.Address == _address);
}
