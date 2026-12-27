namespace SimpleClickIt.Clicking;

/// <summary>The parts of the game window that its own interface covers, where a click would not reach a label.</summary>
internal sealed class HudAreas(GameController gameController)
{
    private const int RefreshMs = 250;
    private const float WindowEdge = 3f;

    // The globes and what stands next to them are not one element, so they go by the size of the window.
    private const float GlobesTop = 0.784f;
    private const float LeftGlobesWidth = 1 / 3.4f;
    private const float RightGlobesWidth = 1 - 2.12f / 3f;
    private const float FlasksHeight = 0.625f;
    private const float FlasksWidth = 0.555f;
    private const float SkillsWidth = 0.79f;

    private List<RectangleF> _covered = [];
    private Vector2 _size;
    private long _refreshedAt = long.MinValue / 2;

    /// <param name="point">In the game window, counted from its top left corner.</param>
    public bool IsClickable(Vector2 point)
    {
        if (Environment.TickCount64 - _refreshedAt >= RefreshMs)
            Refresh();
        return point.X >= WindowEdge && point.Y >= WindowEdge && point.X <= _size.X - WindowEdge && point.Y <= _size.Y - WindowEdge
            && !_covered.Exists(area => ClickPoint.Holds(area, point));
    }

    private void Refresh()
    {
        _refreshedAt = Environment.TickCount64;
        _size = gameController.Window.GetWindowRectangleTimeCache.Size;
        List<RectangleF> covered = [.. Globes(_size)];
        if (gameController.IngameState?.IngameUi is { } ui)
        {
            foreach (Element? element in Elements(ui, gameController.Area.CurrentArea?.IsTown == true))
            {
                if (element is { Address: not 0, IsVisible: true } && element.GetClientRect() is { Width: > 1, Height: > 1 } rect)
                    covered.Add(rect);
            }
        }
        _covered = covered;
    }

    internal static IEnumerable<RectangleF> Globes(Vector2 window)
    {
        float top = window.Y * GlobesTop, height = window.Y - top;
        foreach ((float width, bool left) in new[] { (window.X * LeftGlobesWidth, true), (window.X * RightGlobesWidth, false) })
        {
            float globe = Math.Min(height, width);
            float flasks = (width - globe) * FlasksWidth;
            float skills = flasks * SkillsWidth;
            yield return Block(0, globe, globe, left);
            yield return Block(globe, flasks, height * FlasksHeight, left);
            yield return Block(globe + flasks, skills, height * FlasksHeight, left);
        }

        RectangleF Block(float fromSide, float width, float height, bool left)
            => new(left ? fromSide : window.X - fromSide - width, window.Y - height, width, height);
    }

    private static IEnumerable<Element?> Elements(IngameUIElements ui, bool inTown)
    {
        // Buffs and debuffs
        yield return Child(ui.Root, 1, 17);
        yield return Child(ui.Root, 1, 18);

        // Experience bar and the buttons and notices along the edges
        yield return Child(ui.GameUI, 0);
        yield return Child(ui.GameUI, 11);
        if (Child(ui.GameUI, 7) is { } buttons)
        {
            for (int i = 0; i < Math.Min(buttons.ChildCount, 40); i++)
            {
                Element? button = buttons.GetChildAtIndex(i);
                if (i is not (17 or 18 or 19))
                {
                    yield return button;
                    continue;
                }
                for (int j = 0; j < Math.Min(button?.ChildCount ?? 0, 40); j++)
                    yield return button!.GetChildAtIndex(j);
            }
        }

        yield return Child(ui.ChatPanel, 1, 2, 2);
        if (!inTown)
            yield return Child(ui.Map, 2, 1);
        if (Child(ui.QuestTracker, 0, 0, 0) is { } quests)
        {
            for (int i = 0; i < Math.Min(quests.ChildCount, 40); i++)
                yield return Child(quests.GetChildAtIndex(i), 0, 1, 0);
        }

        yield return Child(ui.ExpeditionDetonatorElement, 1, 0);
        yield return Child(ui.ExpeditionDetonatorElement, 1, 0, 0);
    }

    private static Element? Child(Element? element, params ReadOnlySpan<int> path)
    {
        foreach (int index in path)
        {
            if (element is not { Address: not 0 } || element.ChildCount <= index)
                return null;
            element = element.GetChildAtIndex(index);
        }
        return element;
    }
}
