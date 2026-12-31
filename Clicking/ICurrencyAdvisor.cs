using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Decides for some mechanics which of the ticked currency to use and when to open them, instead of always using all of it first.</summary>
internal interface ICurrencyAdvisor
{
    /// <summary>Whether it decides on this mechanic right now.</summary>
    bool Advises(Mechanic mechanic);

    /// <param name="ticked">What it may use. When it wants to use anything else, that is left to the player.</param>
    CurrencyStep Next(long id, IReadOnlyCollection<LabelCurrency> ticked);

    /// <summary>Call this after a click on the button of a currency that it advised.</summary>
    void Clicked(long id, LabelCurrency currency);
}
