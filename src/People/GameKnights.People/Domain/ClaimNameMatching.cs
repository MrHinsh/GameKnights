namespace GameKnights.People.Domain;

/// <summary>
/// The claim step's name finding (FR-006a, UX-0003): before any typing, a few name-only members whose names are
/// closest to the name on the sign-in; once the person types, the names that match. Never the whole list.
/// </summary>
public static class ClaimNameMatching
{
    /// <summary>At most this many suggestions before any typing.</summary>
    public const int SuggestionLimit = 5;

    /// <summary>At most this many matches for what was typed.</summary>
    public const int SearchLimit = 8;

    /// <summary>
    /// The names closest to <paramref name="signInName"/>, best first: a shared first name, then shared words,
    /// then a shared start, then the smallest edit distance between first names. Names with nothing in common
    /// are left out, so a newcomer may see fewer than <see cref="SuggestionLimit"/>, or none.
    /// </summary>
    public static IReadOnlyList<T> Suggest<T>(IEnumerable<T> candidates, Func<T, string> name, string? signInName)
    {
        var mine = Words(signInName);
        if (mine.Count == 0)
        {
            return [];
        }

        return candidates
            .Select(c => (c, score: Score(mine, Words(name(c)))))
            .Where(x => x.score > 0)
            .OrderByDescending(x => x.score)
            .ThenBy(x => name(x.c), StringComparer.OrdinalIgnoreCase)
            .Take(SuggestionLimit)
            .Select(x => x.c)
            .ToList();
    }

    /// <summary>
    /// The names matching what was typed: every typed word must start a word of the name (or appear in it).
    /// Names starting with the query come first. At most <see cref="SearchLimit"/>; nothing for an empty query.
    /// </summary>
    public static IReadOnlyList<T> Search<T>(IEnumerable<T> candidates, Func<T, string> name, string? query)
    {
        var typed = Words(query);
        if (typed.Count == 0)
        {
            return [];
        }

        return candidates
            .Select(c => (c, words: Words(name(c)), full: Normalise(name(c))))
            .Where(x => typed.All(t => x.full.Contains(t, StringComparison.Ordinal)))
            .OrderByDescending(x => x.full.StartsWith(typed[0], StringComparison.Ordinal))
            .ThenByDescending(x => typed.Count(t => x.words.Any(w => w.StartsWith(t, StringComparison.Ordinal))))
            .ThenBy(x => name(x.c), StringComparer.OrdinalIgnoreCase)
            .Take(SearchLimit)
            .Select(x => x.c)
            .ToList();
    }

    private static int Score(List<string> mine, List<string> theirs)
    {
        if (theirs.Count == 0)
        {
            return 0;
        }

        var score = 0;
        if (mine[0] == theirs[0])
        {
            score += 1000;
        }

        score += 100 * theirs.Count(w => mine.Contains(w));
        if (mine[0].Length >= 2 && theirs[0].Length >= 2 && mine[0][..2] == theirs[0][..2])
        {
            score += 20;
        }

        var distance = EditDistance(mine[0], theirs[0]);
        if (distance <= 2 && Math.Min(mine[0].Length, theirs[0].Length) > distance * 2)
        {
            score += 10 * (3 - distance);
        }

        return score;
    }

    /// <summary>Levenshtein distance between two words.</summary>
    public static int EditDistance(string a, string b)
    {
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var current = new int[b.Length + 1];
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            previous = current;
        }

        return previous[b.Length];
    }

    private static string Normalise(string? s) => (s ?? "").Trim().ToLowerInvariant();

    private static List<string> Words(string? s) =>
        Normalise(s).Split([' ', '-', '.', ',', '\'', '(', ')'], StringSplitOptions.RemoveEmptyEntries).ToList();
}
