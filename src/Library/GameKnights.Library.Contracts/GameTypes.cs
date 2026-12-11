namespace GameKnights.Library.Contracts;

/// <summary>
/// A game's types (FR-013, FR-018a, T248; boards 32 and 32b): BGG's subdomains. A BGG game takes them from the
/// family ranks of its BGG thing; a game not on BGG takes them from whoever adds or edits it. A game with none is
/// "Unclassified", which the shared game finder offers as a choice like any type.
/// </summary>
public static class GameTypes
{
    public const string Strategy = "Strategy";
    public const string Thematic = "Thematic";
    public const string Wargames = "Wargames";
    public const string Family = "Family";
    public const string Party = "Party";
    public const string Abstract = "Abstract";
    public const string Customizable = "Customizable";
    public const string ChildrensGames = "ChildrensGames";

    /// <summary>Not a type a game has: what a game with no types shows, and a finder choice.</summary>
    public const string Unclassified = "Unclassified";

    /// <summary>Every type, in the order the boards list them.</summary>
    public static IReadOnlyList<string> All { get; } = [Strategy, Thematic, Wargames, Family, Party, Abstract, Customizable, ChildrensGames];

    /// <summary>The finder's choices: every type, then Unclassified.</summary>
    public static IReadOnlyList<string> Choices { get; } = [.. All, Unclassified];

    /// <summary>The words a person sees for a type ("Children's" for ChildrensGames).</summary>
    public static string Label(string type) => type == ChildrensGames ? "Children's" : type;

    /// <summary>A type from its value or its words, case ignored; null when it is not a type (Unclassified included).</summary>
    public static string? Parse(string? text)
    {
        var t = text?.Trim() ?? "";
        return All.FirstOrDefault(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase) || string.Equals(Label(x), t, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The known types among those given, each once, in the boards' order; anything else is dropped.</summary>
    public static IReadOnlyList<string> Normalise(IEnumerable<string>? types)
    {
        var known = (types ?? []).Select(Parse).OfType<string>().ToHashSet();
        return All.Where(known.Contains).ToList();
    }

    /// <summary>Finder choices as given (types or Unclassified), each once, in the boards' order.</summary>
    public static IReadOnlyList<string> NormaliseChoices(IEnumerable<string>? chosen)
    {
        var list = (chosen ?? []).Select(c => c?.Trim() ?? "").ToList();
        var known = Normalise(list).ToList();
        if (list.Any(c => string.Equals(c, Unclassified, StringComparison.OrdinalIgnoreCase)))
        {
            known.Add(Unclassified);
        }

        return known;
    }

    /// <summary>What a card shows: its types, or Unclassified when it has none.</summary>
    public static IReadOnlyList<string> Shown(IReadOnlyList<string>? types) => types is { Count: > 0 } ? types : [Unclassified];

    /// <summary>
    /// The finder's rule: with no choice every game matches; otherwise a game matches when it has any chosen type,
    /// a game with none matching Unclassified.
    /// </summary>
    public static bool Matches(IReadOnlyList<string>? types, IReadOnlyCollection<string>? chosen)
    {
        var choices = NormaliseChoices(chosen);
        return choices.Count == 0 || Shown(types).Any(choices.Contains);
    }
}
