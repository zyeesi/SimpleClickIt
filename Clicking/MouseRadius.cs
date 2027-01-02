namespace SimpleClickIt.Clicking;

/// <summary>Limits clicking to what is near the mouse, when that is turned on.</summary>
internal sealed class MouseRadius(GameController gameController, SimpleClickItSettings settings)
{
    /// <summary>Tells for each target whether it is near enough to a point in the game window.</summary>
    public Func<ClickTarget, bool> Around(Vector2 mouse)
    {
        if (!settings.OnlyNearMouse.Value)
            return _ => true;
        return Circle(mouse) is { } circle ? target => circle.DistanceTo(target.WholeArea()) <= settings.NearMouseRadius.Value : _ => false;
    }

    /// <summary>Null while there is no player or camera to measure with.</summary>
    public GroundCircle? Circle(Vector2 mouse) => gameController.Player is { IsValid: true } player
        ? GroundCircle.Around(mouse, player.Pos, gameController.IngameState.Camera.WorldToScreen) : null;
}
