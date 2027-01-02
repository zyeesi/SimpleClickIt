namespace SimpleClickIt.Clicking;

/// <summary>While a ritual is going on, labels outside of its circle still show, but cannot be clicked. The game does not mark those, so this goes by how far they are from the altar.</summary>
internal sealed class RitualCircle(GameController gameController)
{
    /// <summary>In grid units. The wall around the circle was measured to begin between 91 and 94 from the altar.</summary>
    public const int Radius = 92;

    private const string Altar = "Metadata/Terrain/Leagues/Ritual/RitualRuneObject";

    /// <summary>The altar's state is 0 before the ritual, 2 during it and 3 once it is finished.</summary>
    private const int GoingOn = 2;

    /// <summary>Where the altar of the ritual that is going on stands, or null without one.</summary>
    public Vector2? Center()
    {
        foreach (Entity entity in gameController.EntityListWrapper.ValidEntitiesByType[EntityType.Terrain])
        {
            if (entity.Path == Altar && entity.TryGetComponent(out StateMachine machine)
                && machine.States?.Any(state => state is { Name: "current_state", Value: GoingOn }) == true)
                return entity.GridPos;
        }
        return null;
    }

    /// <summary>Everything can be clicked while there is no ritual.</summary>
    public static bool Allows(Vector2? center, Vector2 position) => center is not { } altar || Vector2.Distance(altar, position) <= Radius;
}
