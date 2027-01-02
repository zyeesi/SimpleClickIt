using SimpleClickIt.Clicking;

namespace SimpleClickIt.UI;

/// <summary>Writes whether it is clicking and a warning on the screen, and draws the previews of ranges around the player and the mouse.</summary>
internal sealed class Overlay(GameController gameController, ExileCore2.Graphics graphics, SimpleClickItSettings settings, MouseDriver mouse,
    MouseRadius mouseRadius)
{
    private const float LineGap = 2f;
    private const float CircleThickness = 3f;
    private const int CircleSegments = 64;

    /// <summary>Circles of the same size are drawn this far inside of each other, or only the last one would show.</summary>
    private const float CircleGap = 6f;

    private static readonly Color Background = Color.FromArgb(160, 0, 0, 0);

    /// <param name="pause">Why nothing is clicked, or null while it runs.</param>
    public void Draw(string? pause, string? warning, string? clickLog)
    {
        DrawPreviews();
        List<(string Text, Color Color)> lines = [];
        if (settings.ShowStatus.Value)
            lines.Add(pause == null ? ("SimpleClickIt", Color.LawnGreen) : ($"SimpleClickIt: {pause}", Color.Red));
        if (warning != null)
            lines.Add((warning, Color.Orange));
        if (clickLog != null)
            lines.Add((clickLog, Color.DeepSkyBlue));

        Vector2 window = gameController.Window.GetWindowRectangleTimeCache.Size;
        Vector2[] sizes = [.. lines.Select(line => graphics.MeasureText(line.Text))];
        float x = window.X * settings.StatusX.Value / 100f;
        float y = KeepInside(window.Y * settings.StatusY.Value / 100f, 0, window.Y - sizes.Sum(size => size.Y + LineGap));
        for (int i = 0; i < lines.Count; i++)
        {
            float half = sizes[i].X / 2;
            graphics.DrawTextWithBackground(lines[i].Text, new Vector2(KeepInside(x, half, window.X - half), y), lines[i].Color, FontAlign.Center, Background);
            y += sizes[i].Y + LineGap;
        }
    }

    /// <summary>Text that is longer than the window starts at its edge.</summary>
    internal static float KeepInside(float value, float min, float max) => Math.Max(min, Math.Min(value, max));

    private void DrawPreviews()
    {
        if (gameController.IsLoading || gameController.Player is not { IsValid: true } player)
            return;
        if (settings.OnlyNearMouse.Value && settings.ShowMouseRadius.Value && mouseRadius.Circle(mouse.PlayerPosition) is { } circle)
            graphics.DrawPolyLine(circle.Outline(settings.NearMouseRadius.Value, CircleSegments), Color.Cyan, CircleThickness);
        (ToggleNode Show, int Distance, Color Color)[] previews =
        [
            (settings.ShowClickDistance, settings.ClickRange.Value, Color.LawnGreen),
            (settings.LazyModeNormalMonsterPreview, settings.LazyModeNormalMonsterBlockDistance, settings.LazyModeNormalMonsterColor.Value),
            (settings.LazyModeMagicMonsterPreview, settings.LazyModeMagicMonsterBlockDistance, settings.LazyModeMagicMonsterColor.Value),
            (settings.LazyModeRareMonsterPreview, settings.LazyModeRareMonsterBlockDistance, settings.LazyModeRareMonsterColor.Value),
            (settings.LazyModeUniqueMonsterPreview, settings.LazyModeUniqueMonsterBlockDistance, settings.LazyModeUniqueMonsterColor.Value)
        ];
        List<int> drawn = [];
        foreach ((ToggleNode show, int distance, Color color) in previews)
        {
            if (!show.Value || distance <= 0)
                continue;
            float radius = distance * GroundCircle.GridToWorld - drawn.Count(other => other == distance) * CircleGap;
            drawn.Add(distance);
            if (radius > 0)
                graphics.DrawCircleInWorld(player.Pos, radius, color, CircleThickness, CircleSegments, followTerrain: true);
        }
    }
}
