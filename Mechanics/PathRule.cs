namespace SimpleClickIt.Mechanics;

/// <summary>
/// One line of an entry's Paths. Terms are joined with &amp; and all of them have to hold, ignoring case. A term is part of the
/// path; with a leading ^ the path must start with it, and with a trailing $ it must end with it. A ! before all that turns it around.
/// </summary>
internal sealed class PathRule
{
    private readonly record struct Term(string Text, bool Exclude, bool AtStart, bool AtEnd);

    private readonly Term[] _terms;

    private PathRule(Term[] terms) => _terms = terms;

    /// <summary>Null for a line that has nothing to look for. Excluded terms alone would match almost everything.</summary>
    public static PathRule? Parse(string? line)
    {
        List<Term> terms = [];
        foreach (string part in (line ?? "").Split('&', StringSplitOptions.TrimEntries))
        {
            bool exclude = part.StartsWith('!');
            string text = exclude ? part[1..].Trim() : part;
            bool atStart = text.StartsWith('^');
            if (atStart)
                text = text[1..].Trim();
            bool atEnd = text.EndsWith('$');
            if (atEnd)
                text = text[..^1].Trim();
            if (text.Length > 0)
                terms.Add(new Term(text, exclude, atStart, atEnd));
        }

        return terms.Any(term => !term.Exclude) ? new PathRule([.. terms]) : null;
    }

    public bool Matches(string path) => _terms.All(term => Holds(term, path));

    private static bool Holds(Term term, string path) => term.Exclude != (term switch
    {
        { AtStart: true, AtEnd: true } => path.Equals(term.Text, StringComparison.OrdinalIgnoreCase),
        { AtStart: true } => path.StartsWith(term.Text, StringComparison.OrdinalIgnoreCase),
        { AtEnd: true } => path.EndsWith(term.Text, StringComparison.OrdinalIgnoreCase),
        _ => Contains(path, term.Text)
    });

    private static bool Contains(string path, string text)
    {
        // Item classes have to start a path segment, so that Items/Quest is not found in SomeItems/Quest.
        bool startsSegment = text.StartsWith("Items/", StringComparison.OrdinalIgnoreCase);
        for (int at = path.IndexOf(text, StringComparison.OrdinalIgnoreCase); at >= 0; at = path.IndexOf(text, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            if (!startsSegment || at == 0 || path[at - 1] == '/')
                return true;
        }

        return false;
    }
}
