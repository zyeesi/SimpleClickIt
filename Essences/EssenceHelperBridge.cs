using ExileCore2.Shared.Helpers;

namespace SimpleClickIt.Essences;

/// <summary>Unknown is an answer that this version does not know. It is left alone like Leave, but reported as what it is.</summary>
internal enum EssenceStep { Unavailable, NotSeen, Wait, Leave, Unknown, Open, Exalt, Corrupt }

/// <summary>
/// Follows the EssenceHelper plugin's advice on essences: use an Exalted Orb, use a Vaal Orb, or release the monster. EssenceHelper
/// owns the decision, the inventory check and the wait after each orb. SimpleClickIt only finds and clicks what it names.
/// </summary>
/// <param name="isPluginEnabled">Whether EssenceHelper is loaded and turned on, or null while plugins are still being loaded.</param>
internal sealed class EssenceHelperBridge(SimpleClickItSettings settings, Func<PluginBridge?> getPluginBridge, Func<bool?> isPluginEnabled,
    Func<long>? clock = null)
{
    private readonly record struct Methods(
        Func<long, (string Action, string Reason, double? ExpectedProfit)> GetAction,
        Func<long, string, int?, int?, int?, bool> OrbClicked);

    public const int InterfaceVersion = 2;

    /// <summary>EssenceHelper may only be reloading. Essences are left alone for this long before the bridge turns itself off.</summary>
    public const int LostGraceMs = 3_000;
    private const int CheckEveryMs = 250;

    /// <summary>
    /// How long one essence may hold up clicking without an orb being clicked, and how long it is then passed over. Without this,
    /// an orb button that cannot be reached would stop everything else from being clicked.
    /// </summary>
    public const int MostHoldMs = 6_000;
    public const int PassOverMs = 3_000;
    private const int HoldGapMs = 1_000;
    private const int WarningMs = 3_000;

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private long _heldId;
    private long _heldSince;
    private long _heldAt;
    private long _passedOverId;
    private long _passedOverUntil;
    private string? _warning;
    private long _warningUntil;
    private long _nextCheckAt;
    private long? _lostSince;

    public string? Warning => _clock() < _warningUntil ? _warning : null;

    /// <summary>Whether EssenceHelper is running and speaks the same version, as of the last <see cref="Update"/>.</summary>
    public bool IsAvailable { get; private set; }

    /// <summary>The orb to click for a step, with the end of its icon's texture.</summary>
    public static (string Name, string Icon)? OrbFor(EssenceStep step) => step switch
    {
        EssenceStep.Exalt => ("Exalted Orb", "/CurrencyAddModToRare.dds"),
        EssenceStep.Corrupt => ("Vaal Orb", "/CurrencyVaal.dds"),
        _ => null
    };

    public static bool? IsPluginEnabled(PluginManager? manager)
    {
        try
        {
            if (manager?.Plugins.Any(wrapper => wrapper.IsEnable && wrapper.Plugin?.GetType().FullName == "EssenceHelper.EssenceHelper") == true)
                return true;
            return manager?.AllPluginsLoaded == true ? false : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Call this every frame. Turns the bridge off once EssenceHelper is gone.</summary>
    public void Update()
    {
        long now = _clock();
        if (now < _nextCheckAt)
            return;
        _nextCheckAt = now + CheckEveryMs;
        IsAvailable = TryConnect(out _, out _);
        if (IsAvailable || !settings.UseEssenceHelperBridge.Value || isPluginEnabled() == null)
        {
            _lostSince = null;
            return;
        }

        _lostSince ??= now;
        if (now - _lostSince < LostGraceMs)
            return;
        _lostSince = null;
        settings.UseEssenceHelperBridge.Value = false;
    }

    private bool TryConnect(out Methods methods, out string problem)
    {
        methods = default;
        problem = "EssenceHelper is not enabled and running";
        try
        {
            if (isPluginEnabled() != true || getPluginBridge() is not { } bridge
                || bridge.GetMethod<Func<int>>("EssenceHelper.InterfaceVersion") is not { } version)
                return false;
            problem = "EssenceHelper and SimpleClickIt versions do not match";
            if (version() != InterfaceVersion
                || bridge.GetMethod<Func<long, (string, string, double?)>>("EssenceHelper.GetAction") is not { } getAction
                || bridge.GetMethod<Func<long, string, int?, int?, int?, bool>>("EssenceHelper.OrbClicked") is not { } orbClicked)
                return false;
            methods = new Methods(getAction, orbClicked);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private (EssenceStep Step, string Reason) Read(long id)
    {
        if (!TryConnect(out Methods methods, out string problem))
            return (EssenceStep.Unavailable, problem);
        try
        {
            (string action, string reason, _) = methods.GetAction(id);
            return action switch
            {
                "Exalt" => (EssenceStep.Exalt, reason),
                "Corrupt" => (EssenceStep.Corrupt, reason),
                "Open" => (EssenceStep.Open, reason),
                "Wait" => (EssenceStep.Wait, reason),
                "NotSeen" => (EssenceStep.NotSeen, reason),
                "Leave" => (EssenceStep.Leave, reason),
                _ => (EssenceStep.Unknown, $"EssenceHelper gave an unknown answer: '{action}' ({reason})")
            };
        }
        catch (Exception)
        {
            return (EssenceStep.Unavailable, "EssenceHelper did not answer");
        }
    }

    /// <summary>Whether the player lets SimpleClickIt take this step. One that is off is left to the player.</summary>
    private bool IsAllowed(EssenceStep step) => step switch
    {
        EssenceStep.Exalt => settings.EssenceHelperExalt.Value,
        EssenceStep.Corrupt => settings.EssenceHelperCorrupt.Value,
        EssenceStep.Open => settings.EssenceHelperRelease.Value,
        _ => false
    };

    /// <summary>What to click on an essence, or null when there is nothing to click now and it must not hold up anything else.</summary>
    public EssenceStep? Next(long id)
    {
        if (id == _passedOverId && _clock() < _passedOverUntil
            || !IsAllowed(EssenceStep.Exalt) && !IsAllowed(EssenceStep.Corrupt) && !IsAllowed(EssenceStep.Open))
            return null;
        (EssenceStep step, string reason) = Read(id);
        if (step is EssenceStep.Leave or EssenceStep.Unknown or EssenceStep.Unavailable)
            Warn(reason);
        return IsAllowed(step) ? step : null;
    }

    /// <summary>Whether a step is still the advice, and still wanted. Checked again right before each click.</summary>
    public bool CanStillTake(long id, EssenceStep step) => settings.UseEssenceHelperBridge.Value && IsAllowed(step) && Read(id).Step == step;

    /// <summary>Reports a click on an orb. If EssenceHelper does not note it, the essence is passed over for a while.</summary>
    /// <param name="clickDelayMs">The time between two clicks, which is also how soon an orb without effect may be clicked again.</param>
    public void Clicked(long id, EssenceStep step, int clickDelayMs)
    {
        _heldId = 0;
        bool noted = false;
        try
        {
            noted = TryConnect(out Methods methods, out _) && methods.OrbClicked(id, step.ToString(), clickDelayMs, null, null);
        }
        catch (Exception)
        {
            // Not noted.
        }

        // Its next advice may not know about this orb, so give the game time to show what the orb did.
        if (!noted)
            PassOver(id);
    }

    /// <summary>Call this each time that an essence holds up clicking. After too long it is passed over for a while.</summary>
    public void Hold(long id, string reason)
    {
        long now = _clock();
        if (_heldId != id || now - _heldAt > HoldGapMs)
            _heldSince = now;
        _heldId = id;
        _heldAt = now;
        if (now - _heldSince < MostHoldMs)
            return;
        _heldId = 0;
        PassOver(id);
        Warn(reason);
    }

    private void PassOver(long id) => (_passedOverId, _passedOverUntil) = (id, _clock() + PassOverMs);

    private void Warn(string reason) => (_warning, _warningUntil) = ($"Essence: {reason}", _clock() + WarningMs);
}
