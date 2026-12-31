using ExileCore2.Shared.Helpers;
using SimpleClickIt.Clicking;
using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Essences;

/// <summary>
/// Follows the EssenceHelper plugin's advice on essences: use an Exalted Orb, use a Vaal Orb, or release the monster. EssenceHelper
/// owns the decision and the wait after each orb, and knows nothing about buttons. Finding and clicking them is up to SimpleClickIt.
/// </summary>
/// <param name="isPluginEnabled">Whether EssenceHelper is loaded and turned on, or null while plugins are still being loaded.</param>
internal sealed class EssenceHelperBridge(SimpleClickItSettings settings, Func<PluginBridge?> getPluginBridge, Func<bool?> isPluginEnabled,
    Func<long>? clock = null) : ICurrencyAdvisor
{
    private readonly record struct Methods(
        Func<long, (string Action, string Reason, double? ExpectedProfit)> GetAction,
        Func<long, string, int?, int?, int?, bool> OrbClicked);

    public const int InterfaceVersion = 2;

    // What EssenceHelper calls the use of an orb.
    private const string ExaltAction = "Exalt";
    private const string CorruptAction = "Corrupt";

    private const int CheckEveryMs = 250;

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private long _passedOverId;
    private long _passedOverUntil;
    private long _nextCheckAt;

    /// <summary>Whether EssenceHelper is running and speaks the same version, as of the last <see cref="Update"/>.</summary>
    public bool IsAvailable { get; private set; }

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

    /// <summary>Call this every frame. While EssenceHelper is gone the bridge stays on, and essences are left alone.</summary>
    public void Update()
    {
        long now = _clock();
        if (now < _nextCheckAt)
            return;
        _nextCheckAt = now + CheckEveryMs;
        IsAvailable = TryConnect(out _, out _);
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

    /// <summary>While the bridge is on, EssenceHelper decides, even when it is not running.</summary>
    public bool Advises(Mechanic mechanic) => mechanic.Kind == MechanicKind.Essences && settings.UseEssenceHelperBridge.Value;

    /// <summary>What to do with an essence. Ask again right before each click, because the advice can change.</summary>
    public CurrencyStep Next(long id, IReadOnlyCollection<LabelCurrency> ticked)
    {
        if (id == _passedOverId && _clock() < _passedOverUntil)
            return new CurrencyStep(CurrencyAction.Wait);
        CurrencyStep step = Read(id);
        // It has nothing else to say about this one until the player has used that orb.
        return step.Action == CurrencyAction.Use && !ticked.Contains(step.Currency) ? new CurrencyStep(CurrencyAction.Wait) : step;
    }

    private CurrencyStep Read(long id)
    {
        if (!TryConnect(out Methods methods, out string problem))
            return LeftAlone(problem);
        try
        {
            (string action, string reason, _) = methods.GetAction(id);
            return action switch
            {
                ExaltAction => new CurrencyStep(CurrencyAction.Use, LabelCurrency.Exalted),
                CorruptAction => new CurrencyStep(CurrencyAction.Use, LabelCurrency.Vaal),
                "Open" => new CurrencyStep(CurrencyAction.Open),
                "Wait" or "NotSeen" => new CurrencyStep(CurrencyAction.Wait),
                "Leave" => new CurrencyStep(CurrencyAction.Leave, Reason: reason),
                _ => new CurrencyStep(CurrencyAction.Leave, Reason: $"EssenceHelper gave an unknown answer: '{action}' ({reason})")
            };
        }
        catch (Exception)
        {
            return LeftAlone("EssenceHelper did not answer");
        }
    }

    private static CurrencyStep LeftAlone(string problem) => new(CurrencyAction.Leave, Reason: $"left alone, because {problem}");

    /// <summary>
    /// Reports a click on an orb. If EssenceHelper does not note it, the essence is ignored for as long as after giving up. EssenceHelper
    /// would give up on orbs without effect for good, so it is told not to: ClickLoop gives up for a while instead.
    /// </summary>
    public void Clicked(long id, LabelCurrency currency)
    {
        bool noted = false;
        try
        {
            // EssenceHelper waits 3 times the latency if that is longer.
            noted = TryConnect(out Methods methods, out _)
                && methods.OrbClicked(id, currency == LabelCurrency.Vaal ? CorruptAction : ExaltAction, settings.SameTargetWaitMs.Value, null, int.MaxValue);
        }
        catch (Exception)
        {
            // Not noted.
        }

        // Its next advice may not know about this orb, so give the game time to show what the orb did.
        if (!noted)
            (_passedOverId, _passedOverUntil) = (id, _clock() + settings.RetryWaitMs.Value);
    }
}
