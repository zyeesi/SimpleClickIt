using ExileCore2.Shared.Helpers;

namespace SimpleClickIt.Essences;

internal enum EssenceStep { Unavailable, NotSeen, Wait, Leave, Open, Exalt, Corrupt }

/// <summary>
/// Follows the EssenceHelper plugin's advice on essences: use an Exalted Orb, use a Vaal Orb, or open. EssenceHelper owns the
/// decision, the inventory check and the wait after each orb. SimpleClickIt only finds and clicks what it names.
/// </summary>
internal sealed class EssenceHelperBridge(Func<PluginBridge?> getPluginBridge, Func<long>? clock = null)
{
    public const int InterfaceVersion = 1;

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

    public string? Warning => _clock() < _warningUntil ? _warning : null;

    /// <summary>The orb to click for a step, with the end of its icon's texture.</summary>
    public static (string Name, string Icon)? OrbFor(EssenceStep step) => step switch
    {
        EssenceStep.Exalt => ("Exalted Orb", "/CurrencyAddModToRare.dds"),
        EssenceStep.Corrupt => ("Vaal Orb", "/CurrencyVaal.dds"),
        _ => null
    };

    public (EssenceStep Step, string Reason) Read(long id)
    {
        try
        {
            PluginBridge? bridge = getPluginBridge();
            if (bridge?.GetMethod<Func<int>>("EssenceHelper.InterfaceVersion") is not { } version)
                return (EssenceStep.Unavailable, "EssenceHelper is missing, or too old to have the bridge");
            if (version() != InterfaceVersion || bridge.GetMethod<Func<long, (string Action, string Reason)>>("EssenceHelper.GetAction") is not { } getAction)
                return (EssenceStep.Unavailable, "EssenceHelper and SimpleClickIt versions do not match");

            (string action, string reason) = getAction(id);
            return (action switch
            {
                "Exalt" => EssenceStep.Exalt,
                "Corrupt" => EssenceStep.Corrupt,
                "Open" => EssenceStep.Open,
                "Wait" => EssenceStep.Wait,
                "NotSeen" => EssenceStep.NotSeen,
                _ => EssenceStep.Leave
            }, reason);
        }
        catch (Exception)
        {
            return (EssenceStep.Unavailable, "EssenceHelper did not answer");
        }
    }

    /// <summary>The next step on an essence, or null when it is left alone for now and must not hold up anything else.</summary>
    public EssenceStep? Next(long id, out string reason)
    {
        (EssenceStep step, reason) = Read(id);
        if (id == _passedOverId && _clock() < _passedOverUntil)
            return null;
        if (step is not (EssenceStep.Leave or EssenceStep.Unavailable))
            return step;
        Warn(reason);
        return null;
    }

    public void Clicked(long id, EssenceStep step)
    {
        _heldId = 0;
        try
        {
            getPluginBridge()?.GetMethod<Action<long, string>>("EssenceHelper.OrbClicked")?.Invoke(id, step.ToString());
        }
        catch (Exception)
        {
            Warn("EssenceHelper did not answer");
        }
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
        _passedOverId = id;
        _passedOverUntil = now + PassOverMs;
        Warn(reason);
    }

    private void Warn(string reason) => (_warning, _warningUntil) = ($"Essence: {reason}", _clock() + WarningMs);
}
