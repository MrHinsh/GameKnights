using System.Text.RegularExpressions;
using GameKnights.SharedKernel;

namespace GameKnights.Seating.Contracts;

/// <summary>
/// How a strategy names a person or a game in what it could not satisfy (FR-045): it knows only ids, so it
/// writes a token that the screen turns into the person's or the game's name.
/// </summary>
public static partial class WarningText
{
    public static string Person(PersonId person) => $"{{person:{person.Value}}}";

    public static string Game(GameId game) => $"{{game:{game.Value}}}";

    /// <summary>The text with each token replaced by a name.</summary>
    public static string Resolve(string text, Func<PersonId, string> person, Func<GameId, string> game) =>
        Token().Replace(text, m => m.Groups[1].Value == "person"
            ? person(new PersonId(Guid.Parse(m.Groups[2].Value)))
            : game(new GameId(Guid.Parse(m.Groups[2].Value))));

    /// <summary>The people and games a text names.</summary>
    public static (IReadOnlyList<PersonId> People, IReadOnlyList<GameId> Games) Named(IEnumerable<string> texts)
    {
        var matches = texts.SelectMany(t => Token().Matches(t)).ToList();
        return (
            matches.Where(m => m.Groups[1].Value == "person").Select(m => new PersonId(Guid.Parse(m.Groups[2].Value))).Distinct().ToList(),
            matches.Where(m => m.Groups[1].Value == "game").Select(m => new GameId(Guid.Parse(m.Groups[2].Value))).Distinct().ToList());
    }

    [GeneratedRegex(@"\{(person|game):([0-9a-fA-F-]{36})\}")]
    private static partial Regex Token();
}
