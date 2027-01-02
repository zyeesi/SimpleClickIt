using System.Runtime.InteropServices;

namespace SimpleClickIt.Clicking;

/// <summary>
/// Glides the cursor to a target and back, for when that is turned on. It takes small steps on a thread of its own, because HUD draws
/// fewer frames than the screen can show. The thread only runs during a trip.
/// </summary>
internal sealed class SmoothMouse(GameController gameController, SimpleClickItSettings settings)
{
    private const int StepMs = 4;

    /// <summary>When HUD hangs or unloads the plugin during a trip, the mouse is let go after this long.</summary>
    private const int SilenceMs = 500;

    private readonly Lock _lock = new();
    private readonly SmoothTrip _trip = new();
    private Thread? _thread;
    private double _lastUpdateAt;

    // All in screen coordinates, like the trip.
    private RectangleF _window;
    private Vector2 _placed;
    private Vector2 _point;

    private Func<Vector2?> _anchor = () => null;
    private Vector2? _anchoredAt;
    private bool _isTargetGone;

    private SmoothMouseSettings Options => settings.SmoothMouse;

    /// <summary>A trip that has begun is also finished this way after the toggle was turned off.</summary>
    public bool IsOn => Options.Enabled.Value || IsAway;

    public bool IsAway
    {
        get
        {
            lock (_lock)
                return _trip.IsAway;
        }
    }

    public bool IsReturning
    {
        get
        {
            lock (_lock)
                return _trip.IsReturning;
        }
    }

    /// <summary>Where the player would have the mouse in the game window, or null while it is there anyway.</summary>
    public Vector2? Home
    {
        get
        {
            lock (_lock)
                return _trip.IsAway ? _trip.Home - _window.TopLeft : null;
        }
    }

    /// <summary>Call this every frame.</summary>
    public void Update()
    {
        RectangleF window = gameController.Window.GetWindowRectangleTimeCache;
        lock (_lock)
        {
            _window = window;
            _lastUpdateAt = Now;
            if (!_trip.IsAway || _trip.IsReturning || _anchoredAt == null)
                return;
        }

        // Reading the game can take a moment, so the thread does not have to wait for it.
        Vector2? anchor = ReadAnchor();
        lock (_lock)
        {
            _isTargetGone = anchor == null;
            if (anchor is { } at)
                _trip.Follow(_point + at - _anchoredAt.Value);
        }
    }

    /// <summary>What the next target moves along with, such as the corner of its label. Null once it is gone.</summary>
    public void Follow(Func<Vector2?> anchor) => _anchor = anchor;

    /// <param name="point">In the game window.</param>
    /// <returns>False when it was called off on the way.</returns>
    public async SyncTask<bool> MoveTo(Vector2 point, Func<bool> isWanted)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
            return false;
        Go(point);
        while (!HasArrived())
        {
            await TaskUtils.NextFrame();
            if (_isTargetGone || !isWanted())
                return false;
        }
        return true;
    }

    public void Return()
    {
        lock (_lock)
        {
            if (_trip.IsAway && !_trip.IsReturning)
                _trip.Return(Now, SmoothPath.Duration(_trip.DistanceHome, LongTrip, Options.ReturnTimeMs.Value), RandomBend());
        }
    }

    /// <summary>Nothing is left to click for now.</summary>
    public void Finish()
    {
        if (settings.RestoreCursorInLazyMode.Value)
            Return();
        else
            Stop();
    }

    /// <summary>Lets go of the mouse right away.</summary>
    public void Stop()
    {
        lock (_lock)
            _trip.Stop();
    }

    private static double Now => Clock.Exact;

    private float LongTrip => _window.Height / 2;

    private float RandomBend() => Options.Curve.Value / 100f * (Random.Shared.NextSingle() * 2 - 1);

    private void Go(Vector2 point)
    {
        Vector2? anchor = ReadAnchor();
        lock (_lock)
        {
            if (!_trip.IsAway)
            {
                _placed = ReadCursor();
                _trip.Start(_placed);
            }
            _point = point + _window.TopLeft;
            (_anchoredAt, _isTargetGone) = (anchor, false);
            _trip.Go(_point, Now, SmoothPath.Duration(_trip.DistanceTo(_point), LongTrip, Options.MoveTimeMs.Value), RandomBend(), Options.Overshoot.Value / 100f);
            if (_thread != null)
                return;
            _thread = new Thread(Run) { IsBackground = true, Name = "SimpleClickIt smooth mouse", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }
    }

    /// <summary>Where the corner of the label is now, or null once it is gone.</summary>
    public Vector2? ReadAnchor()
    {
        try
        {
            return _anchor() is { } at && float.IsFinite(at.X) && float.IsFinite(at.Y) ? at : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Also true when the trip was ended from elsewhere. The cursor is then not on the target, which is checked before a click.</summary>
    private bool HasArrived()
    {
        lock (_lock)
            return !_trip.IsAway || _trip.HasArrived(Now);
    }

    private void Run()
    {
        // Without this, Windows can turn a wait of 4 ms into one of 15.
        _ = TimeBeginPeriod(1);
        try
        {
            while (true)
            {
                Thread.Sleep(StepMs);
                lock (_lock)
                {
                    if (Now - _lastUpdateAt > SilenceMs)
                        _trip.Stop();
                    if (_trip.IsAway)
                        Place();
                    if (_trip.IsAway)
                        continue;
                    _thread = null;
                    return;
                }
            }
        }
        finally
        {
            _ = TimeEndPeriod(1);
        }
    }

    private void Place()
    {
        Vector2 cursor = ReadCursor();
        Vector2 at = _trip.Step(cursor - _placed, Now, _window);
        int x = (int)MathF.Round(at.X), y = (int)MathF.Round(at.Y);
        if (x != (int)cursor.X || y != (int)cursor.Y)
            SetCursorPos(x, y);
        // Read again instead of taking it for granted: a pixel off in every step would count as movement by the player.
        _placed = ReadCursor();
    }

    private Vector2 ReadCursor() => GetCursorPos(out Pixel at) ? new Vector2(at.X, at.Y) : _placed;

    [StructLayout(LayoutKind.Sequential)]
    private struct Pixel
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Pixel point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint milliseconds);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static extern uint TimeEndPeriod(uint milliseconds);
}
