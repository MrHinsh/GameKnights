using GameKnights.People.Contracts;

namespace GameKnights.Api.Client.Screens;

/// <summary>
/// A club name offered while someone types their name to join (FR-314-1, FR-101-4; data-model.md, NameSuggestion):
/// the person's id, so one tap joins the right person when two share a name, their name, and the date of the last night
/// they came to ("last came {date}", board 17d), or none if they never came.
/// </summary>
public sealed record NameSuggestion(Guid Id, string Name, DateOnly? LastCame);

/// <summary>How typed letters match club names: a word of the name (or the whole name) starts like them, ignoring case and accents.</summary>
public static class NameSuggestions
{
    /// <summary>Letters needed before any name is suggested.</summary>
    public const int MinLetters = 2;

    /// <summary>The most names one answer holds.</summary>
    public const int Max = 5;

    public static bool TooShort(string? typed) => PersonNames.MatchKey(typed).Length < MinLetters;

    /// <summary>The names that start like <paramref name="typed"/>: whole-name matches first, then by name; at most <see cref="Max"/>.</summary>
    public static IEnumerable<T> Match<T>(IEnumerable<T> people, Func<T, string> name, string? typed)
    {
        var key = PersonNames.MatchKey(typed);
        if (key.Length < MinLetters)
        {
            return [];
        }

        return people
            .Select(p => (Person: p, Name: name(p), Key: PersonNames.MatchKey(name(p))))
            .Where(p => p.Key.StartsWith(key, StringComparison.Ordinal) || p.Key.Split(' ').Any(w => w.StartsWith(key, StringComparison.Ordinal)))
            .OrderByDescending(p => p.Key.StartsWith(key, StringComparison.Ordinal))
            .ThenBy(p => p.Name, StringComparer.CurrentCulture)
            .Take(Max)
            .Select(p => p.Person);
    }
}
