using System.Runtime.InteropServices;

namespace SimpleClickIt.Clicking;

internal enum ClickResult
{
    Clicked,

    /// <summary>The game saw something else under the cursor, or there was no way to get the cursor onto it.</summary>
    NotHovered,

    /// <summary>The cursor did not stay on it, or the click was no longer wanted.</summary>
    Cancelled
}

/// <param name="Aims">How many times the cursor was put on it. More than once means that it was off it again in between.</param>
/// <param name="Reason">Why it was not clicked.</param>
internal readonly record struct ClickAttempt(ClickResult Result, int Aims = 0, string? Reason = null);

/// <summary>Moves the cursor and clicks. Points are in the game window, counted from its top left corner.</summary>
internal sealed class MouseDriver(GameController gameController, SimpleClickItSettings settings, Pacing pacing)
{
    /// <summary>The game needs a moment to notice where the cursor went.</summary>
    private const int SettleMs = 10;

    public const string TargetMoved = "Target moved";
    public const string MouseMoved = "Mouse moved";

    private readonly CursorReturn _return = new();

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
    /// Moves to a point, waits until the right thing is under the cursor, and clicks it. When the cursor is off the target
    /// again before the click, because the target or the mouse moved, it aims again right away.
    /// </summary>
    /// <param name="aimAgain">Where the target is now, or null when it is gone or covered.</param>
    /// <param name="isOver">Whether the game sees the cursor over what should be clicked.</param>
    /// <param name="problem">Why a click is no longer wanted, or null.</param>
    /// <param name="isOn">Whether a click at this point would hit the target.</param>
    public async SyncTask<ClickAttempt> Click(Vector2 point, Func<Vector2?> aimAgain, Func<bool> isOver, Func<string?> problem, Func<Vector2, bool> isOn)
    {
        for (int aims = 1; ; aims++)
        {
            ClickAttempt attempt = await ClickOnce(point, isOver, problem, isOn);
            if (attempt.Reason is not (TargetMoved or MouseMoved) || aims >= settings.AimsPerClick.Value)
                return attempt with { Aims = aims };
            if (aimAgain() is not { } next)
                return new ClickAttempt(ClickResult.Cancelled, aims, "Gone or covered");
            point = next;
        }
    }

    private async SyncTask<ClickAttempt> ClickOnce(Vector2 point, Func<bool> isOver, Func<string?> problem, Func<Vector2, bool> isOn)
    {
        // On the way there, only the target can be in the wrong place.
        string? OnTheWay() => FindProblem(problem(), isOn, point, point);
        string? There() => FindProblem(problem(), isOn, point, Position);

        if (OnTheWay() is { } early)
            return new ClickAttempt(ClickResult.Cancelled, Reason: early);
        if (!await Move(point, () => OnTheWay() == null))
            return new ClickAttempt(ClickResult.Cancelled, Reason: OnTheWay() ?? TargetMoved);
        await Delay(SettleMs + (settings.RandomiseClickTiming.Value ? Random.Shared.Next(settings.RandomClickDelayMs.Value + 1) : 0));
        await WaitFor(() => isOver() || There() != null, pacing.ReactionMs);
        if (There() is { } late)
            return new ClickAttempt(ClickResult.Cancelled, Reason: late);
        if (!isOver())
            return new ClickAttempt(ClickResult.NotHovered, Reason: "Not hovered");
        Input.Click(MouseButtons.Left);
        return new ClickAttempt(ClickResult.Clicked);
    }

    /// <summary>
    /// Why a click at the cursor would be wrong, or null. Which of the two moved is only told apart for the reach log.
    /// </summary>
    /// <param name="point">Where the cursor was put.</param>
    internal static string? FindProblem(string? problem, Func<Vector2, bool> isOn, Vector2 point, Vector2 cursor)
        => problem ?? (isOn(cursor) ? null : isOn(point) ? MouseMoved : TargetMoved);

    /// <summary>Remembers where the cursor is, for <see cref="Restore"/>.</summary>
    public Vector2 Remember()
    {
        Vector2 cursor = Position;
        _return.Start(cursor);
        return cursor;
    }

    /// <summary>Moves the cursor back to where it would be now if it had not been moved from here.</summary>
    public void Restore() => Set(_return.Point(Position, gameController.Window.GetWindowRectangleTimeCache.Size));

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
                if (!canMove())
                    return false;
            }
        }

        Set(point);
        return true;
    }

    private void Set(Vector2 point)
    {
        // The cursor only stands on whole pixels.
        point = new Vector2(MathF.Round(point.X), MathF.Round(point.Y));
        _return.Placing(Position, point);
        Moves++;
        Input.SetCursorPos(point + WindowCorner);
    }

    private static int PointerSpeed()
    {
        const uint getMouseSpeed = 0x0070;
        return ReadSystemParameter(getMouseSpeed, 0, out int speed, 0) ? speed : 10;
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadSystemParameter(uint action, uint parameter, out int value, uint flags);
}
