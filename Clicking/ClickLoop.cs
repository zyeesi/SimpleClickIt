using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Decides each frame whether to click, and carries out one click at a time over as many frames as it takes.</summary>
internal sealed class ClickLoop(GameController gameController, SimpleClickItSettings settings, ClickGate gate, LazyBlocker lazyBlocker, MouseDriver mouse,
    ClickSpots spots, TargetFinder finder, ButtonClicker buttons, ICurrencyAdvisor advisor, ClickLog clickLog, InventoryReader inventory,
    Ranges ranges, RitualCircle ritual, MouseRadius mouseRadius, Pacing pacing, Action<string> logError)
{
    /// <summary>After a pass in which nothing was clicked, how long until the next look. Looking in every frame would cost FPS for nothing.</summary>
    public const int IdleMs = 30;
    private const int ErrorEveryMs = 5_000;
    private const int WarningMs = 3_000;

    /// <summary>A Rare strongbox has at most three prefixes and three suffixes.</summary>
    private const int MostModifiers = 6;

    private readonly ToggleKey _offKey = new();

    // Until when something is left alone after a click, or after one that was called off.
    private readonly Dictionary<uint, long> _restsUntil = [];

    // What was clicked and should be left alone for this many seconds once the character uses it.
    private readonly Dictionary<uint, int> _restsAfterUse = [];

    // Items that were clicked and that the character has not started to pick up.
    private readonly HashSet<uint> _clickedItems = [];
    private readonly Interactions _interactions = new();
    private readonly WaitingClicks _waitingClicks = new();
    private readonly Retries _retries = new(settings, pacing);
    private readonly CurrencyUse _currency = new(pacing);

    // Currency that was clicked, with how many the player had, until it is used or given up on.
    private readonly Dictionary<uint, (ClickTarget Target, LabelCurrencyInfo Info, int Count, long At)> _clickedCurrency = [];
    private SyncTask<bool>? _pass;
    private long _nextPassAt;
    private long _nextErrorAt;
    private string? _hardPause = "Not ready";
    private bool _isBypassing;
    private string? _warning;
    private long _warningUntil;

    /// <summary>Why nothing is clicked, or only what bypasses it, or null while everything runs.</summary>
    public string? Pause => _hardPause ?? (lazyBlocker.Soft.Reason is { } reason ? _isBypassing ? $"{reason} (some bypass this)" : reason : null);

    /// <summary>Why something is left to the player, for a moment, or null.</summary>
    public string? Warning => Clock.Now < _warningUntil ? _warning : null;

    /// <summary>Forgets everything about the last area.</summary>
    public void Clear()
    {
        _pass = null;
        LeaveMouse();
        _restsUntil.Clear();
        _retries.Clear();
        _currency.Clear();
        _clickedCurrency.Clear();
        _restsAfterUse.Clear();
        _clickedItems.Clear();
        _interactions.Clear();
        _waitingClicks.Clear();
    }

    public void Update()
    {
        FollowInteraction();
        _hardPause = FindHardPause();
        if (_pass != null)
            TaskUtils.RunOrRestart(ref _pass, () => null!);
        // Unless it goes straight to the next thing, the mouse gets all the way back first. The player keeps it until another click would
        // not replace the last one, and then the next look comes right away.
        else if (_hardPause == null && Clock.Now >= _nextPassAt && (GoesStraightToNext || !mouse.IsReturning) && !_waitingClicks.IsFull(Clock.Now))
            _pass = RunPass();
    }

    private string? FindHardPause()
    {
        bool inFront = gameController.Window.IsForeground();
        if (_offKey.Update(HeldKey.IsDown(settings.LazyModeDisableKey), inFront))
            return "Off";
        if (inFront && !settings.HasOneLazyPauseKey && HeldKey.IsDown(settings.LazyModeHoldPauseKey))
            return "Pause hotkey held";
        return gate.GetReason() ?? lazyBlocker.GetReason();
    }

    private async SyncTask<bool> RunPass()
    {
        bool clicked = false;
        try
        {
            clicked = await ClickNext();
            for (bool more = clicked; more && GoesStraightToNext && _hardPause == null;)
                more = await ClickNext();
        }
        catch (Exception e)
        {
            // Game memory can change at any moment, so a failed read only ends this pass.
            if (Clock.Now >= _nextErrorAt)
            {
                _nextErrorAt = Clock.Now + ErrorEveryMs;
                logError(e.ToString());
            }
        }

        LeaveMouse();
        _nextPassAt = Clock.Now + (clicked ? 0 : IdleMs);
        return clicked;
    }

    private bool GoesStraightToNext => settings.GoStraightToNext.Value && settings.RestoreCursorInLazyMode.Value;

    /// <summary>For when there is nothing more to click. The cursor is still away after going from one thing to the next, or after an error.</summary>
    private void LeaveMouse()
    {
        if (mouse.IsAway && settings.RestoreCursorInLazyMode.Value)
            mouse.Restore();
        mouse.Stay();
    }

    /// <returns>Whether something was clicked. When it goes straight to the next thing, the cursor is then still away.</returns>
    private async SyncTask<bool> ClickNext()
    {
        CheckClickedCurrency(Clock.Now);
        if (settings.VerifyCursorInGameWindowBeforeClick.Value && !mouse.IsInWindow || _interactions.BlocksEverything)
            return false;
        _isBypassing = lazyBlocker.Soft.Reason != null && finder.HasBypass;
        if (lazyBlocker.Soft.Reason != null && !_isBypassing)
            return false;

        foreach (ClickTarget target in Targets())
        {
            Vector2 cursor = mouse.Remember();
            long cursorMoves = mouse.Moves;
            mouse.Follow(() => target.IsStillThere() ? target.WholeArea().TopLeft : null);
            bool? done = await Handle(target, cursor);
            if (done == true)
                await MouseDriver.Delay(settings.StayAfterClickMs.Value);
            if (done == true && GoesStraightToNext)
                return true;
            if (settings.RestoreCursorInLazyMode.Value && mouse.Moves != cursorMoves)
                mouse.Restore();
            if (done != null)
                return done.Value;
        }

        return false;
    }

    private string? FindProblem(ClickTarget target, int range)
        => PauseOf(target) ?? gate.GetReason(fresh: true) ?? (!IsWithin(target, range) ? "Out of range"
            : RitualCircle.Allows(ritual.Center(), target.Entity.GridPos) ? null : "Outside of the ritual");

    private string? PauseOf(ClickTarget target) => _hardPause ?? lazyBlocker.Soft.For(target.Entry);

    /// <summary>Goes by what the character does, whether the player or this clicked it.</summary>
    private void FollowInteraction()
    {
        long now = Clock.Now;
        try
        {
            uint? current = gameController.Player is { } player && player.TryGetComponent(out Actor actor) && actor.Action.HasFlag(ActionFlags.UsingAbility)
                && actor.CurrentAction is { Skill.Name: LazyBlocker.InteractionSkill } action ? action.Target?.Id ?? 0 : null;
            _interactions.Update(current, now);
            _waitingClicks.Update(current, pacing.AfterClickMs, now);
            if (current is not { } id)
                return;
            // It lies there a little longer while the character picks it up, and may have waited for its turn for a while.
            if (_clickedItems.Remove(id))
                _restsUntil[id] = now + pacing.AfterClickMs;
            if (_restsAfterUse.Remove(id, out int seconds))
            {
                _restsUntil[id] = now + seconds * 1000L;
                _retries.Worked(id);
            }
        }
        catch (Exception)
        {
            // The next frame reads it again.
        }
    }

    /// <summary>Only clicks that did not use the currency count towards giving up, whoever decided to use it.</summary>
    private void CheckClickedCurrency(long now)
    {
        foreach ((uint id, var click) in _clickedCurrency.ToArray())
        {
            if (inventory.Count(click.Info.Path) < click.Count)
            {
                _clickedCurrency.Remove(id);
                _retries.Worked(id);
            }
            else if (_retries.IsWaiting(id, now) && now - click.At >= pacing.AfterClickMs)
            {
                _clickedCurrency.Remove(id);
                Warn(click.Target, $"clicked the {click.Info.Name} {settings.RetriesBeforeGivingUp.Value} times without effect");
            }
        }
    }

    /// <summary>What to click, in priority order, and the closest first within a mechanic.</summary>
    private IEnumerable<ClickTarget> Targets()
    {
        long now = Clock.Now;
        Func<ClickTarget, bool> isNearMouse = mouseRadius.Around(mouse.PlayerPosition);
        Vector2? altar = ritual.Center();
        return finder.Find()
            .Where(target => PauseOf(target) == null && !_retries.IsWaiting(target.Id, now) && !(_restsUntil.TryGetValue(target.Id, out long until) && now < until)
                && RitualCircle.Allows(altar, target.Entity.GridPos) && isNearMouse(target))
            .OrderBy(target => target.Mechanic.Priority).ThenBy(target => target.Entity.DistancePlayer).ToList();
    }

    /// <summary>True once something was clicked, false to end the pass without a click, and null to go on with the next target.</summary>
    private async SyncTask<bool?> Handle(ClickTarget target, Vector2 cursor)
    {
        bool isAdvised = advisor.Advises(target.Mechanic);
        if (isAdvised || target.Entry.UseCurrency is { Count: > 0 } && !target.IsItem && target.Label != null)
        {
            CurrencyStep step = isAdvised ? AdviceFor(target)
                : _currency.Next(target.Id, target.Entry.UseCurrency!, target.Entry.LeaveWithoutCurrency, FactsOf(target), Clock.Now);
            if (step.Action == CurrencyAction.Leave)
                Warn(target, step.Reason!);
            if (step.Action == CurrencyAction.Use)
                return await UseCurrency(target, step.Currency, isAdvised);
            if (step.Action != CurrencyAction.Open)
                return null;
        }

        int range = ranges.Click(target.Mechanic);
        if (!IsWithin(target, range))
            return null;
        // Clicking what comes after it would keep the character busy, so that its turn never comes.
        if (target.Entry.WaitForInteraction && _interactions.IsBusy)
            return false;
        // What takes several clicks, such as a monolith, is clicked again once the character is done with the last one.
        if (_interactions.Current == target.Id)
            return null;
        return await Open(target, cursor, () => FindProblem(target, range)
            ?? (isAdvised && AdviceFor(target).Action != CurrencyAction.Open ? "Advice changed" : null));
    }

    private CurrencyStep AdviceFor(ClickTarget target) => advisor.Next(target.Id, target.Entry.UseCurrency ?? []);

    private async SyncTask<bool?> UseCurrency(ClickTarget target, LabelCurrency currency, bool isAdvised)
    {
        if (!IsWithin(target, ranges.Currency))
            return null;
        int? count = inventory.Count(LabelCurrencyInfo.Of(currency).Path);
        // The advice can come whether or not the player has any.
        if (isAdvised && count == 0)
            return null;
        if (await ClickCurrency(target, currency, IsStillWanted) is not { } result)
            return null;
        // Whether it did anything is for the advisor to tell.
        if (result.Clicked && isAdvised)
            advisor.Clicked(target.Id, currency);
        else if (result.Clicked)
            _currency.Clicked(target.Id, currency, count, Clock.Now);
        // A hidden button of an essence can be flagged like one that shows, and most essences cannot be exalted.
        else if (result.GaveUp != null && !isAdvised && target.Layout == LabelLayout.Essence && currency == LabelCurrency.Exalted)
            _currency.Skip(target.Id, currency);
        else if (result.GaveUp != null)
            Warn(target, result.GaveUp);
        return result.Clicked;

        bool IsStillWanted() => advisor.Advises(target.Mechanic) == isAdvised && (isAdvised
            ? AdviceFor(target) is { Action: CurrencyAction.Use } step && step.Currency == currency
            : target.Entry.UseCurrency?.Contains(currency) == true);
    }

    /// <summary>
    /// Clicks the button of a currency. Null when it is covered: whatever lies over it may be clicked in the meantime, which is often
    /// what frees it.
    /// </summary>
    /// <returns>Whether it was clicked, which it is not while the character is busy, and after the last try for now, why it was not.</returns>
    private async SyncTask<(bool Clicked, string? GaveUp)?> ClickCurrency(ClickTarget target, LabelCurrency currency, Func<bool> isStillWanted)
    {
        LabelCurrencyInfo info = LabelCurrencyInfo.Of(currency);
        if (buttons.IsCovered(target, info.Icon, info.Name))
            return null;
        // Nothing after it is clicked in the meantime, which would keep the character busy.
        if (_interactions.IsBusy)
            return (false, null);
        int? count = inventory.Count(info.Path);
        (ClickAttempt attempt, string problem) = await buttons.ClickByIcon(target, info.Icon, info.Name,
            () => FindProblem(target, ranges.Currency) ?? (isStillWanted() ? null : "No longer wanted"));
        if (attempt.Result == ClickResult.Clicked)
        {
            _retries.Clicked(target.Id, Clock.Now);
            if (count is { } held)
                _clickedCurrency[target.Id] = (target, info, held, Clock.Now);
            clickLog.Clicked(target, attempt, currency.ToString(), () => inventory.Count(info.Path));
            return (true, null);
        }
        clickLog.Failed(target, attempt, currency.ToString());
        if (attempt.Result == ClickResult.Cancelled)
            Rest(target);
        bool gaveUp = attempt.Result == ClickResult.NotHovered && _retries.Missed(target.Id, Clock.Now);
        return (false, gaveUp ? $"could not click the {info.Name}: {problem}" : null);
    }

    private CurrencyFacts FactsOf(ClickTarget target)
    {
        Lazy<string> text = new(() => LabelReader.ReadText(target.Label!.Label) ?? "");
        // Nothing can be used on it any more, whatever buttons seem to be left.
        Lazy<bool> isCorrupted = new(() => text.Value.Contains("\nCorrupted\n", StringComparison.OrdinalIgnoreCase)
            || target.Entity.TryGetComponent(out StateMachine machine) && machine.States?.Any(state => state is { Name: "is_corrupted", Value: not 0 }) == true);
        return new CurrencyFacts(
            currency => LabelCurrencyInfo.Of(currency) is var info && buttons.HasButton(target, info.Icon, info.Name),
            currency => IsNeeded(target, currency, text.Value),
            currency => inventory.Count(LabelCurrencyInfo.Of(currency).Path),
            currency => isCorrupted.Value || CurrencyRules.IsRuledOut(currency, RarityOf(target), text.Value));
    }

    /// <summary>Null for an essence, whose rarity is that of the monster in it.</summary>
    private static ObjectMagicProperties? MagicOf(ClickTarget target)
        => target.Layout != LabelLayout.Essence && target.Entity.TryGetComponent(out ObjectMagicProperties magic) ? magic : null;

    private static MonsterRarity? RarityOf(ClickTarget target) => MagicOf(target)?.Rarity;

    /// <summary>Ordinary chests never take any.</summary>
    private bool CanTakeCurrency(ClickTarget target) => target.Layout != LabelLayout.Other || buttons.HasButtons(target);

    /// <summary>Whether a currency could be used, for when its button is missing because the player has none. When in doubt it is not.</summary>
    private bool IsNeeded(ClickTarget target, LabelCurrency currency, string labelText)
    {
        if (!CanTakeCurrency(target))
            return false;
        return currency switch
        {
            LabelCurrency.Wisdom => CurrencyRules.IsUnidentified(labelText),
            LabelCurrency.Alchemy => RarityOf(target) == MonsterRarity.White,
            // Whether an essence takes one depends on the Atlas passives.
            LabelCurrency.Exalted => MagicOf(target) is { Rarity: MonsterRarity.Rare, Mods.Count: < MostModifiers },
            _ => true
        };
    }

    private void Warn(ClickTarget target, string problem)
        => (_warning, _warningUntil) = ($"{(target.Entity.RenderName is { Length: > 0 } name ? name : target.Entry.Name)}: {problem}", Clock.Now + WarningMs);

    /// <param name="problem">Why it should no longer be clicked, or null.</param>
    private async SyncTask<bool?> Open(ClickTarget target, Vector2 cursor, Func<string?> problem)
    {
        // The part of an object that reacts to the mouse is not always where it stands, so every second try goes for its middle.
        if (target.Element == null)
            target = target with { AimsAtMiddle = _retries.MissesOf(target.Id) % 2 == 1 };
        LabelButtons ownButtons = LabelButtons.None;
        Vector2? Aim(bool again)
        {
            RectangleF area = target.Area();
            ownButtons = target.Buttons();
            // The cursor was off it again, which is least likely to happen in its middle.
            Vector2? near = again ? area.Center : settings.ClickNearestPart.Value ? cursor : null;
            return spots.Pick(area, [.. target.LabelsOver(area), .. ownButtons.Areas], near);
        }

        Vector2? AimAgain()
        {
            target.Labels.Refresh();
            return target.IsStillThere() ? Aim(again: true) : null;
        }

        if (Aim(again: false) is not { } at)
            return null;

        ClickAttempt attempt = await mouse.Click(at, AimAgain, () => IsOver(target, ownButtons), problem,
            point => target.IsStillAt(point) && spots.IsFree(point, ownButtons.Areas), () => !_waitingClicks.IsFull(Clock.Now));
        if (attempt.Result != ClickResult.Clicked)
        {
            clickLog.Failed(target, attempt);
            if (attempt.Result == ClickResult.NotHovered)
                _retries.Missed(target.Id, Clock.Now);
            else
                Rest(target);
            return false;
        }

        _retries.Clicked(target.Id, Clock.Now);
        _interactions.Clicked(target.Id, target.Entry.WaitForInteraction, pacing.ReactionMs, Clock.Now);
        _waitingClicks.Clicked(target.Id, pacing.AfterClickMs, Clock.Now);
        Rest(target);
        if (target.IsItem)
            _clickedItems.Add(target.Id);
        if (target.Entry.LazyReclickSeconds > 0)
            _restsAfterUse[target.Id] = target.Entry.LazyReclickSeconds;
        clickLog.Clicked(target, attempt);
        return true;
    }

    private void Rest(ClickTarget target) => _restsUntil[target.Id] = Clock.Now + pacing.AfterClickMs;

    private static bool IsWithin(ClickTarget target, int range) => target.Entity.DistancePlayer <= range;

    private bool IsOver(ClickTarget target, LabelButtons ownButtons)
    {
        bool isTargeted = target.Entity.TryGetComponent(out Targetable targetable) && targetable.isTargeted;
        if (target.Element == null)
            return isTargeted;
        // The game also counts something as targeted while the cursor is on a button of its label.
        return LabelReader.IsOver(mouse.Hovered, target.Element, ownButtons)
            || isTargeted && ownButtons.Addresses.Count == 0 && target.Entry.ClickOn == ClickOn.Label;
    }
}
