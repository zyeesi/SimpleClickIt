namespace SimpleClickIt.Clicking;

/// <summary>
/// Where the cursor is on its way to a target and back. All the while it keeps track of where the player would have the mouse without
/// it, called home here. The player's movement counts in full at the start of the way there and all the way back, so there is no jump.
/// </summary>
internal sealed class SmoothTrip
{
    private enum Phase { None, Going, Returning }

    private Phase _phase;
    private Vector2 _at, _startOffset, _target;
    private double _startedAt;
    private float _duration, _bend, _overshoot;

    public bool IsAway => _phase != Phase.None;
    public bool IsReturning => _phase == Phase.Returning;
    public Vector2 Home { get; private set; }

    /// <summary>How far it is back.</summary>
    public float DistanceHome => Vector2.Distance(_at, Home);

    public float DistanceTo(Vector2 target) => Vector2.Distance(_at, target);

    /// <summary>Call this first when it is not away yet.</summary>
    public void Start(Vector2 cursor) => (_at, Home) = (cursor, cursor);

    public void Go(Vector2 target, double now, float duration, float bend, float overshoot)
    {
        _target = target;
        Begin(Phase.Going, now, duration, bend, overshoot);
    }

    public void Return(double now, float duration, float bend) => Begin(Phase.Returning, now, duration, bend, 0);

    public void Stop() => _phase = Phase.None;

    /// <summary>For a target that moves. The cursor stays on it once it is there.</summary>
    public void Follow(Vector2 target) => _target = target;

    public bool HasArrived(double now) => _phase == Phase.Going && now - _startedAt >= _duration;

    /// <param name="hand">How far the player moved the mouse since the last step.</param>
    /// <returns>Where the cursor belongs now.</returns>
    public Vector2 Step(Vector2 hand, double now, RectangleF window)
    {
        Home = Vector2.Clamp(Home + hand, window.TopLeft, Vector2.Max(window.TopLeft, window.BottomRight - Vector2.One));
        float time = _duration > 0 ? Math.Clamp((float)((now - _startedAt) / _duration), 0, 1) : 1;
        _at = SmoothPath.At(Home + _startOffset, _phase == Phase.Going ? _target : Home, _bend, SmoothPath.Progress(time, _overshoot));
        if (_phase == Phase.Returning && time >= 1)
            _phase = Phase.None;
        return _at;
    }

    private void Begin(Phase phase, double now, float duration, float bend, float overshoot)
        => (_phase, _startOffset, _startedAt, _duration, _bend, _overshoot) = (phase, _at - Home, now, duration, bend, overshoot);
}
