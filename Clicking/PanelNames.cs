using System.Text.RegularExpressions;

namespace SimpleClickIt.Clicking;

/// <summary>What to call an open panel.</summary>
internal static partial class PanelNames
{
    private const int LongestTitle = 40;

    /// <summary>An element without a text gives random characters, nearly always from here on. Titles in Chinese, Japanese or Korean are left out with them.</summary>
    private const char FirstEastAsian = '\u2E80';

    public static bool IsTitle(string? text)
        => !string.IsNullOrWhiteSpace(text) && text.Length <= LongestTitle && text.All(c => c < FirstEastAsian && !char.IsControl(c)) && text.Any(char.IsLetter);

    /// <summary>"CurrencyExchangePanel" becomes "Currency exchange".</summary>
    public static string FromType(string typeName)
    {
        string name = Suffix().Replace(typeName, "");
        return name.Length == 0 ? "Panel" : name[0] + WordStart().Replace(name[1..], match => " " + match.Value.ToLowerInvariant());
    }

    [GeneratedRegex("(Window|Panel|Element)(Hideout)?$")]
    private static partial Regex Suffix();

    [GeneratedRegex("[A-Z]")]
    private static partial Regex WordStart();
}
