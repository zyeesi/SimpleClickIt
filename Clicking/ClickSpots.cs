namespace SimpleClickIt.Clicking;

/// <summary>The one place that decides where a click goes, for labels, objects and currency buttons alike.</summary>
internal sealed class ClickSpots(HudAreas hud, SimpleClickItSettings settings)
{
    /// <summary>A spot in the area that a click would reach, or null when it is fully covered or off screen.</summary>
    /// <param name="covers">Rectangles over which a click would hit something else.</param>
    /// <param name="mouse">Where the mouse is, to stay close to it, or null to use the whole area.</param>
    public Vector2? Pick(RectangleF area, IReadOnlyList<RectangleF> covers, Vector2? mouse = null)
        => ClickPoint.Pick(area, covers, mouse, settings.RandomiseClickPosition.Value ? Random.Shared : null, hud.IsClickable);

    public bool IsFree(Vector2 point, IReadOnlyList<RectangleF> covers) => ClickPoint.IsFree(point, covers, hud.IsClickable);
}
