namespace SimpleClickIt.UI;

/// <summary>Writes the state of lazy mode and warnings on the screen, and draws the previews of ranges around the player.</summary>
internal sealed class Overlay(GameController gameController, ExileCore2.Graphics graphics, SimpleClickItSettings settings)
{
    private const int StatusTop = 60;

    /// <summary>Distances are in grid units, while circles are drawn in world units.</summary>
    private const float GridToWorld = 250f / 23f;
    private const float CircleThickness = 3f;
    private const int CircleSegments = 64;

    /// <summary>Circles of the same size are drawn this far inside of each other, or only the last one would show.</summary>
    private const float CircleGap = 6f;

    private static readonly Color Background = Color.FromArgb(160, 0, 0, 0);

    /// <param name="lazyPause">Why lazy mode is paused, or null while it runs.</param>
    public void Draw(string? lazyPause, string? warning)
    {
        DrawPreviews();
        Vector2 at = new(gameController.Window.GetWindowRectangleTimeCache.Width / 2, StatusTop);
        if (settings.LazyMode.Value)
            DrawLine(lazyPause == null ? "Lazy Mode" : $"Lazy Mode: {lazyPause}", lazyPause == null ? Color.LawnGreen : Color.Red);
        if (warning != null)
            DrawLine(warning, Color.Orange);

        void DrawLine(string text, Color color)
            => at.Y += graphics.DrawTextWithBackground(text, at, color, FontAlign.Center, Background).Y + 2;
    }

    private void DrawPreviews()
    {
        if (gameController.IsLoading || gameController.Player is not { IsValid: true } player)
            return;
        (ToggleNode Show, int Distance, Color Color)[] previews =
        [
            (settings.ShowClickDistance, settings.ClickDistance.Value, Color.LawnGreen),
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
            float radius = distance * GridToWorld - drawn.Count(other => other == distance) * CircleGap;
            drawn.Add(distance);
            if (radius > 0)
                graphics.DrawCircleInWorld(player.Pos, radius, color, CircleThickness, CircleSegments, followTerrain: true);
        }
    }
}
