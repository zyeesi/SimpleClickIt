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
    public const int SettleMs = 10;

    public const string TargetMoved = "Target moved";
    public const string MouseMoved = "Mouse moved";

    private readonly CursorReturn _return = new();
    private readonly SmoothMouse _smooth = new(gameController, settings);
    private bool _isAway;

    // For following the target after a jump: where the cursor went, and where the target was then. Null while it follows nothing.
    private Vector2 _jumpedTo;
    private Vector2? _anchoredAt;

    private Vector2 WindowCorner => gameController.Window.GetWindowRectangleTimeCache.TopLeft;

    public Vector2 Position => Input.ForceMousePosition - WindowCorner;

    /// <summary>Where the player has the mouse. While the cursor is away for a click, that is where it would be without it.</summary>
    public Vector2 PlayerPosition => _smooth.Home ?? (_isAway ? ReturnPoint : Position);

    private Vector2 ReturnPoint => _return.Point(Position, gameController.Window.GetWindowRectangleTimeCache.Size);

    /// <summary>Whether the cursor was moved from here and not put back yet.</summary>
    public bool IsAway => _isAway;

    /// <summary>Whether it is still gliding back.</summary>
    public bool IsReturning => _smooth.IsReturning;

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

    /// <summary>Call this every frame.</summary>
    public void Update()
    {
        _smooth.Update();
        FollowTarget();
    }

    /// <summary>What the next target moves along with, such as the corner of its label. Null once it is gone.</summary>
    public void Follow(Func<Vector2?> anchor)
    {
        _anchoredAt = null;
        _smooth.Follow(anchor);
    }

    /// <summary>Lets go of the mouse right away, for when the plugin closes.</summary>
    public void Stop() => _smooth.Stop();

    /// <summary>
    /// Moves to a point, waits until the right thing is under the cursor, and clicks it. When the cursor is off the target
    /// again before the click, because the target or the mouse moved, it aims again right away.
    /// </summary>
    /// <param name="aimAgain">Where the target is now, or null when it is gone or covered.</param>
    /// <param name="isOver">Whether the game sees the cursor over what should be clicked.</param>
    /// <param name="problem">Why a click is no longer wanted, or null.</param>
    /// <param name="isOn">Whether a click at this point would hit the target.</param>
    /// <param name="isTurn">Whether it may be clicked yet. Until then, the cursor waits on it. Null to click it right away.</param>
    public async SyncTask<ClickAttempt> Click(Vector2 point, Func<Vector2?> aimAgain, Func<bool> isOver, Func<string?> problem, Func<Vector2, bool> isOn, Func<bool>? isTurn = null)
    {
        long? thereSince = null;
        if (isTurn?.Invoke() == false)
        {
            (string? failure, point, thereSince) = await WaitOnTarget(point, aimAgain, problem, isOn, isTurn);
            if (failure != null)
                return new ClickAttempt(ClickResult.Cancelled, Reason: failure);
        }

        for (int aims = 1; ; aims++)
        {
            ClickAttempt attempt = await ClickOnce(point, isOver, problem, isOn, aims == 1 ? thereSince : null);
            if (attempt.Reason is not (TargetMoved or MouseMoved) || aims >= settings.AimsPerClick.Value)
                return attempt with { Aims = aims };
            if (aimAgain() is not { } next)
                return new ClickAttempt(ClickResult.Cancelled, aims, "Gone or covered");
            point = next;
        }
    }

    /// <summary>Puts the cursor on the target and keeps it there until it may be clicked, however often the label or the mouse moves.</summary>
    /// <returns>Why it is not clicked, or null, with the spot that the cursor was put on last and since when it is there.</returns>
    private async SyncTask<(string? Failure, Vector2 Point, long? ThereSince)> WaitOnTarget(Vector2 point, Func<Vector2?> aimAgain, Func<string?> problem,
        Func<Vector2, bool> isOn, Func<bool> isTurn)
    {
        long? thereSince = null;
        while (!isTurn())
        {
            if (problem() is { } reason)
                return (reason, point, null);
            if (thereSince == null || !isOn(Position))
            {
                if (!isOn(point))
                {
                    if (aimAgain() is not { } next)
                        return ("Gone or covered", point, null);
                    point = next;
                }
                thereSince = await Move(point, () => problem() == null) ? Clock.Now : null;
            }
            await TaskUtils.NextFrame();
        }
        // Smooth movement has followed the label in the meantime.
        return (null, thereSince == null ? point : Position, thereSince);
    }

    /// <param name="thereSince">Since when the cursor is on it already, or null when it has to go there first.</param>
    private async SyncTask<ClickAttempt> ClickOnce(Vector2 point, Func<bool> isOver, Func<string?> problem, Func<Vector2, bool> isOn, long? thereSince)
    {
        string? There() => FindProblem(problem(), isOn, point, Position);

        // Before the cursor is there, only the target can be in the wrong place.
        if (FindProblem(problem(), isOn, point, point) is { } early)
            return new ClickAttempt(ClickResult.Cancelled, Reason: early);
        if (thereSince == null && !await Move(point, () => problem() == null))
            return new ClickAttempt(ClickResult.Cancelled, Reason: problem() ?? TargetMoved);
        long settled = Clock.Now - (thereSince ?? Clock.Now);
        if (settled < SettleMs)
            await Delay((int)(SettleMs - settled));
        await WaitFor(() => isOver() || There() != null, pacing.ReactionMs);
        if (There() is { } late)
            return new ClickAttempt(ClickResult.Cancelled, Reason: late);
        if (!isOver())
            return new ClickAttempt(ClickResult.NotHovered, Reason: "Not hovered");
        Input.Click(MouseButtons.Left);
        return new ClickAttempt(ClickResult.Clicked);
    }

    /// <summary>
    /// Why a click at the cursor would be wrong, or null. Which of the two moved is only told apart for the log.
    /// </summary>
    /// <param name="point">Where the cursor was put.</param>
    internal static string? FindProblem(string? problem, Func<Vector2, bool> isOn, Vector2 point, Vector2 cursor)
        => problem ?? (isOn(cursor) ? null : isOn(point) ? MouseMoved : TargetMoved);

    /// <summary>Remembers where the cursor is, for <see cref="Restore"/>. While it is away, it still belongs where it was before.</summary>
    public Vector2 Remember()
    {
        Vector2 cursor = Position;
        if (!_isAway)
            _return.Start(cursor);
        return cursor;
    }

    /// <summary>Moves the cursor back to where it would be now if it had not been moved from here.</summary>
    public void Restore()
    {
        _isAway = false;
        _anchoredAt = null;
        if (_smooth.IsAway)
            _smooth.Return();
        else
            Set(ReturnPoint);
    }

    /// <summary>From now on the mouse belongs where it is, whether it was put back or not.</summary>
    public void Stay()
    {
        _smooth.Finish();
        _isAway = false;
        _anchoredAt = null;
    }

    public static async SyncTask<bool> Delay(int milliseconds)
    {
        long end = Clock.Now + milliseconds;
        do
            await TaskUtils.NextFrame();
        while (Clock.Now < end);
        return true;
    }

    public static async SyncTask<bool> WaitFor(Func<bool> condition, int milliseconds)
    {
        long end = Clock.Now + milliseconds;
        while (!condition())
        {
            if (Clock.Now >= end)
                return false;
            await TaskUtils.NextFrame();
        }
        return true;
    }

    /// <summary>Glides to a point or jumps there. False when it was called off on the way.</summary>
    private async SyncTask<bool> Move(Vector2 point, Func<bool> isWanted)
    {
        _isAway = true;
        _anchoredAt = null;
        if (!_smooth.IsOn)
        {
            Set(point);
            (_jumpedTo, _anchoredAt) = (point, _smooth.ReadAnchor());
            return true;
        }
        Moves++;
        return await _smooth.MoveTo(point, isWanted);
    }

    private void Set(Vector2 point)
    {
        // The cursor only stands on whole pixels.
        point = new Vector2(MathF.Round(point.X), MathF.Round(point.Y));
        _return.Placing(Position, point);
        Moves++;
        Input.SetCursorPos(point + WindowCorner);
        _return.Placed(Position);
    }

    /// <summary>Keeps the cursor on what it jumped to, which moves on screen while the character runs, as smooth movement does, until it goes back or to the next one.</summary>
    private void FollowTarget()
    {
        if (_anchoredAt is not { } before)
            return;
        if (_smooth.ReadAnchor() is not { } now)
        {
            _anchoredAt = null;
            return;
        }
        Vector2 point = _jumpedTo + now - before, cursor = Position;
        point = new Vector2(MathF.Round(point.X), MathF.Round(point.Y));
        if (point == cursor)
            return;
        _return.PlacingAgain(cursor, point);
        Input.SetCursorPos(point + WindowCorner);
        _return.Placed(Position);
    }
}
