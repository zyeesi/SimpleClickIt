using System.Runtime.InteropServices;

namespace SimpleClickIt.Clicking;

internal enum ClickResult
{
    Clicked,

    /// <summary>The game saw something else under the cursor, or there was no way to get the cursor onto it.</summary>
    NotHovered,

    /// <summary>The player moved the mouse, or the click was no longer wanted.</summary>
    Cancelled
}

/// <summary>Moves the cursor and clicks. Points are in the game window, counted from its top left corner.</summary>
internal sealed class MouseDriver(GameController gameController, SimpleClickItSettings settings)
{
    /// <summary>The game needs a moment to notice where the cursor went.</summary>
    private const int SettleMs = 10;
    private const int HoverTimeoutMs = 120;
    private const float SamePlace = 2f;

    private Vector2 _leftAt;

    private Vector2 WindowCorner => gameController.Window.GetWindowRectangleTimeCache.TopLeft;

    public Vector2 Position => Input.ForceMousePosition - WindowCorner;

    public bool IsInWindow
    {
        get
        {
            Vector2 size = gameController.Window.GetWindowRectangleTimeCache.Size, position = Position;
            return position.X >= 0 && position.Y >= 0 && position.X < size.X && position.Y < size.Y;
        }
    }

    /// <summary>Goes up each time that the cursor is moved from here.</summary>
    public long Moves { get; private set; }

    public Element? Hovered => gameController.IngameState?.UIHoverElement;

    /// <summary>
    /// Moves to a point, waits until the right thing is under the cursor, and clicks it. Nothing is clicked once the player has
    /// moved the mouse away or <paramref name="canClick"/> no longer holds.
    /// </summary>
    /// <param name="isOver">Whether the cursor is over what should be clicked, or null to go by position alone.</param>
    public async SyncTask<ClickResult> Click(Vector2 point, Func<bool>? isOver, Func<bool> canClick)
    {
        if (!canClick() || !await Move(point, canClick))
            return ClickResult.Cancelled;
        await Delay(SettleMs + (settings.RandomiseClickTiming.Value ? Random.Shared.Next(settings.RandomClickDelayMs.Value + 1) : 0));
        if (isOver != null && !await WaitFor(() => isOver() || !canClick(), HoverTimeoutMs))
            return ClickResult.NotHovered;
        if (!canClick() || !IsAt(point))
            return ClickResult.Cancelled;
        if (isOver?.Invoke() == false)
            return ClickResult.NotHovered;
        Input.Click(MouseButtons.Left);
        return ClickResult.Clicked;
    }

    /// <summary>Moves the cursor back, unless the player has moved the mouse since.</summary>
    public void Restore(Vector2 point)
    {
        if (IsAt(_leftAt))
            Set(point);
    }

    public static async SyncTask<bool> Delay(int milliseconds)
    {
        long end = Environment.TickCount64 + milliseconds;
        do
            await TaskUtils.NextFrame();
        while (Environment.TickCount64 < end);
        return true;
    }

    public static async SyncTask<bool> WaitFor(Func<bool> condition, int milliseconds)
    {
        long end = Environment.TickCount64 + milliseconds;
        while (!condition())
        {
            if (Environment.TickCount64 >= end)
                return false;
            await TaskUtils.NextFrame();
        }
        return true;
    }

    private async SyncTask<bool> Move(Vector2 point, Func<bool> canMove)
    {
        if (settings.HumaniseMouseMovement.Value)
        {
            Vector2 size = gameController.Window.GetWindowRectangleTimeCache.Size;
            MousePath path = MousePath.Create(Position, point, new RectangleF(0, 0, size.X, size.Y), PointerSpeed(), Random.Shared.NextSingle() * 2 - 1);
            long start = Environment.TickCount64;
            for (long elapsed = 0; elapsed < path.DurationMs; elapsed = Environment.TickCount64 - start)
            {
                Set(path.At(elapsed));
                await TaskUtils.NextFrame();
                if (!IsAt(_leftAt) || !canMove())
                    return false;
            }
        }

        Set(point);
        return true;
    }

    private void Set(Vector2 point)
    {
        _leftAt = point;
        Moves++;
        Input.SetCursorPos(point + WindowCorner);
    }

    private bool IsAt(Vector2 point) => Vector2.Distance(Position, point) <= SamePlace;

    private static int PointerSpeed()
    {
        const uint getMouseSpeed = 0x0070;
        return ReadSystemParameter(getMouseSpeed, 0, out int speed, 0) ? speed : 10;
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadSystemParameter(uint action, uint parameter, out int value, uint flags);
}
