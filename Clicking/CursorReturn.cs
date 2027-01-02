namespace SimpleClickIt.Clicking;

/// <summary>
/// Works out where the cursor belongs after a click: where it was before, plus how far the player has moved the mouse in the meantime.
/// That way the detour to a label does not change where the player is aiming.
/// </summary>
internal sealed class CursorReturn
{
    /// <summary>A placed cursor can end up a pixel off, which is not the player's doing.</summary>
    private const float SamePlace = 2f;

    private Vector2 _origin, _moved, _placedAt;

    public void Start(Vector2 cursor) => (_origin, _moved, _placedAt) = (cursor, Vector2.Zero, cursor);

    /// <summary>Call this each time before the cursor is placed somewhere.</summary>
    /// <param name="cursor">Where it is right now.</param>
    public void Placing(Vector2 cursor, Vector2 to)
    {
        _moved += Movement(cursor);
        _placedAt = to;
    }

    /// <summary>
    /// Like <see cref="Placing"/>, for when the cursor is placed again in every frame. Every pixel counts then, or else a slow movement of
    /// the player would be lost one frame at a time.
    /// </summary>
    public void PlacingAgain(Vector2 cursor, Vector2 to)
    {
        _moved += cursor - _placedAt;
        _placedAt = to;
    }

    /// <summary>Call this after the cursor was placed, with where it really ended up.</summary>
    public void Placed(Vector2 cursor)
    {
        if (Vector2.Distance(cursor, _placedAt) <= SamePlace)
            _placedAt = cursor;
    }

    public Vector2 Point(Vector2 cursor, Vector2 window) => Vector2.Clamp(_origin + _moved + Movement(cursor), Vector2.Zero, Vector2.Max(Vector2.Zero, window - Vector2.One));

    private Vector2 Movement(Vector2 cursor) => Vector2.Distance(cursor, _placedAt) <= SamePlace ? Vector2.Zero : cursor - _placedAt;
}
