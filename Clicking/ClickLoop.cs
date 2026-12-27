using SimpleClickIt.Essences;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

internal enum ClickMode
{
    Off,
    Hotkey,

    /// <summary>Clicks what the player points at, without a hotkey.</summary>
    Pointing,
    Lazy
}

/// <summary>Decides each frame whether to click, and carries out one click at a time over as many frames as it takes.</summary>
internal sealed class ClickLoop(GameController gameController, SimpleClickItSettings settings, ClickGate gate, LazyBlocker lazyBlocker, MouseDriver mouse,
    HudAreas hud, TargetFinder finder, ButtonClicker buttons, EssenceHelperBridge essences, Action<string> logError)
{
    /// <summary>After a pass that clicked nothing, how long until the next look.</summary>
    private const int IdleMs = 30;
    private const int AfterClickMs = 10;
    private const int ErrorEveryMs = 5_000;

    /// <summary>
    /// A target makes way for the others for a while when it could not be hovered this many times in a row, or when it is
    /// still there after being clicked for this long, such as an item behind a wall.
    /// </summary>
    private const int MostFailures = 3;
    private const int MostClickingMs = 5_000;
    private const int PassOverMs = 2_000;

    private readonly ToggleKey _clickKey = new();
    private readonly ToggleKey _lazyOffKey = new();
    private readonly DropWait _drops = new(settings);
    private readonly Dictionary<uint, long> _lazyClicks = [];
    private readonly Dictionary<uint, long> _passedOver = [];
    private readonly Dictionary<uint, (long First, long Last)> _clicks = [];
    private (uint Id, int Count) _failures;
    private SyncTask<bool>? _pass;
    private long _nextPassAt;
    private long _nextErrorAt;

    public ClickMode Mode { get; private set; }

    /// <summary>Why lazy mode is not clicking, or null while it is.</summary>
    public string? LazyPause { get; private set; }

    /// <summary>Forgets everything about the last area.</summary>
    public void Clear()
    {
        _pass = null;
        _lazyClicks.Clear();
        _passedOver.Clear();
        _clicks.Clear();
        _failures = default;
        _drops.Clear();
    }

    public void Update()
    {
        Mode = ReadMode();
        if (_pass == null && Mode != ClickMode.Off && Environment.TickCount64 >= _nextPassAt && gate.GetReason() == null)
            _pass = RunPass(Mode);
        else if (_pass != null)
            TaskUtils.RunOrRestart(ref _pass, () => null!);
    }

    private ClickMode ReadMode()
    {
        bool inFront = gameController.Window.IsForeground();
        bool clickKey = _clickKey.Update(settings.ClickHotkeyToggleMode.Value, settings.ClickLabelKey.IsPressed(), inFront);
        bool lazyOff = _lazyOffKey.Update(true, HeldKey.IsDown(settings.LazyModeDisableKey), inFront);
        bool lazyHeld = inFront && !settings.HasOneLazyPauseKey && HeldKey.IsDown(settings.LazyModeHoldPauseKey);
        LazyPause = null;
        if (!settings.LazyMode.Value)
            return clickKey ? ClickMode.Hotkey : settings.ClickOnManualUiHoverOnly.Value ? ClickMode.Pointing : ClickMode.Off;

        // Nothing overrides a pause of lazy mode, not even the click hotkey.
        LazyPause = lazyOff ? "Turned off by hotkey" : lazyHeld ? "Pause hotkey held" : gate.GetReason() ?? lazyBlocker.GetReason();
        return LazyPause == null ? ClickMode.Lazy : ClickMode.Off;
    }

    private async SyncTask<bool> RunPass(ClickMode mode)
    {
        bool clicked = false;
        try
        {
            clicked = await ClickNext(mode);
        }
        catch (Exception e)
        {
            // Game memory can change at any moment, so a failed read only ends this pass.
            if (Environment.TickCount64 >= _nextErrorAt)
            {
                _nextErrorAt = Environment.TickCount64 + ErrorEveryMs;
                logError(e.ToString());
            }
        }

        int pause = !clicked ? IdleMs : mode == ClickMode.Lazy ? settings.LazyModeClickLimiting.Value : settings.ClickFrequencyTarget.Value;
        _nextPassAt = Environment.TickCount64 + pause;
        return clicked;
    }

    private async SyncTask<bool> ClickNext(ClickMode mode)
    {
        if (settings.VerifyCursorInGameWindowBeforeClick.Value && !mouse.IsInWindow)
            return false;

        bool lazy = mode == ClickMode.Lazy;
        bool CanClick() => Mode == mode && gate.GetReason(fresh: true) == null;
        Vector2 cursor = mouse.Position;
        List<ClickTarget> targets = Targets(cursor, lazy, pointing: mode == ClickMode.Pointing);
        while (TakeFirst(targets) is { } target)
        {
            long cursorMoves = mouse.Moves;
            bool? done = await Handle(target, cursor, mode, CanClick);
            if (lazy && settings.RestoreCursorInLazyMode.Value && mouse.Moves != cursorMoves)
            {
                await MouseDriver.Delay(done == true ? Math.Max(AfterClickMs, settings.LazyModeRestoreCursorDelayMs.Value) : 0);
                mouse.Restore(cursor);
            }
            if (done != null)
                return done.Value;
        }

        return false;
    }

    private List<ClickTarget> Targets(Vector2 cursor, bool lazy, bool pointing)
    {
        List<ClickTarget> targets = finder.Find();
        long now = Environment.TickCount64;
        targets.RemoveAll(target => _passedOver.TryGetValue(target.Id, out long until) && now < until);
        if (_drops.IsWaiting(finder.ItemLabels, now))
            targets.RemoveAll(target => target.IsItem);
        if (lazy)
            targets.RemoveAll(target => target.Entry.LazyReclickSeconds > 0 && _lazyClicks.TryGetValue(target.Id, out long at)
                && now - at < target.Entry.LazyReclickSeconds * 1000L);
        if (pointing)
            targets.RemoveAll(target => !ClickPoint.Holds(target.Rect, cursor));
        return targets;
    }

    private ClickTarget? TakeFirst(List<ClickTarget> targets)
    {
        // Compared pair by pair instead of sorted: ignoring distance makes the order depend on which two are compared.
        ClickTarget? first = null;
        ClickRank firstRank = default;
        foreach (ClickTarget target in targets)
        {
            Mechanic mechanic = target.Mechanic;
            float distance = target.Entity.DistancePlayer;
            ClickRank rank = new(mechanic.Priority, mechanic.IgnoreDistance && distance <= mechanic.IgnoreDistanceWithin, distance);
            if (first == null || ClickOrder.Compare(rank, firstRank, settings.MechanicPriorityDistancePenalty.Value) < 0)
                (first, firstRank) = (target, rank);
        }

        if (first != null)
            targets.Remove(first);
        return first;
    }

    /// <summary>True once something was clicked, false to end the pass without a click, and null to go on with the next target.</summary>
    private async SyncTask<bool?> Handle(ClickTarget target, Vector2 cursor, ClickMode mode, Func<bool> canClick)
    {
        bool followsAdvice = target.Mechanic.Kind == MechanicKind.Essences && settings.UseEssenceHelperBridge.Value;
        if (followsAdvice)
        {
            if (essences.Next(target.Id, out string reason) is not { } step)
                return null;
            if (step != EssenceStep.Open)
            {
                if (EssenceHelperBridge.OrbFor(step) is { } orb)
                {
                    string? failure = await buttons.ClickByIcon(target, orb.Icon, orb.Name, () => canClick() && essences.Read(target.Id).Step == step);
                    if (failure == null)
                    {
                        essences.Clicked(target.Id, step);
                        return true;
                    }
                    reason = $"could not click the {orb.Name}: {failure}";
                }
                essences.Hold(target.Id, reason);
                return false;
            }
        }

        return await Open(target, cursor, mode, () => canClick() && (!followsAdvice || essences.Read(target.Id).Step == EssenceStep.Open));
    }

    private async SyncTask<bool?> Open(ClickTarget target, Vector2 cursor, ClickMode mode, Func<bool> canClick)
    {
        Vector2? point = mode == ClickMode.Pointing
            ? hud.IsClickable(cursor) && !target.Covers.Any(cover => ClickPoint.Holds(cover, cursor)) ? cursor : null
            : ClickPoint.Pick(target.Rect, target.Covers, settings.ClickNearMouse.Value ? cursor : null,
                settings.RandomiseClickPosition.Value ? Random.Shared : null, hud.IsClickable);
        if (point is not { } at)
            return null;

        // An object has no label to look for under the cursor. The labels of strongboxes and essences hold buttons that use up currency.
        bool verify = target.Element != null
            && (mode != ClickMode.Hotkey || settings.VerifyUIHoverWhenNotLazy.Value || target.Mechanic.Kind != MechanicKind.Normal);
        switch (await mouse.Click(at, verify ? () => IsOver(target) : null, () => canClick() && target.IsStillAt(at)))
        {
            case ClickResult.NotHovered:
                CountFailure(target.Id);
                return false;
            case ClickResult.Cancelled:
                return false;
        }

        long now = Environment.TickCount64;
        CountClick(target.Id, now);
        if (target.Entry.LazyReclickSeconds > 0)
            _lazyClicks[target.Id] = now;
        if (target.Entry.WaitForDrops)
            _drops.Clicked(() => !target.Entity.IsValid || target.Entity.IsOpened, now);
        return true;
    }

    private void CountFailure(uint id)
    {
        _failures = (id, _failures.Id == id ? _failures.Count + 1 : 1);
        if (_failures.Count < MostFailures)
            return;
        _failures = default;
        _passedOver[id] = Environment.TickCount64 + PassOverMs;
    }

    private void CountClick(uint id, long now)
    {
        _failures = default;
        long first = _clicks.TryGetValue(id, out var clicks) && now - clicks.Last < PassOverMs ? clicks.First : now;
        _clicks[id] = (first, now);
        if (now - first < MostClickingMs)
            return;
        _clicks.Remove(id);
        _passedOver[id] = now + PassOverMs;
    }

    private bool IsOver(ClickTarget target)
        => LabelReader.IsOver(mouse.Hovered, target.Element!, target.Mechanic.Kind)
            || target.Mechanic.Kind == MechanicKind.Normal && target.Entry.ClickOn == ClickOn.Label
                && target.Entity.TryGetComponent(out Targetable targetable) && targetable.isTargeted;
}
