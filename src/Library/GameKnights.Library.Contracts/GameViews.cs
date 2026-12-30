namespace GameKnights.Library.Contracts;

/// <summary>A game as the API returns it, from the club's saved games.</summary>
public sealed record GameView(
    Guid Id,
    int? BggId,
    string Name,
    string? ImageUrl,
    int MinPlayers,
    int MaxPlayers,
    int? BestPlayers,
    int PlayingTimeMinutes,
    decimal Weight,
    decimal BggRating,
    IReadOnlyList<string>? Mechanisms = null,
    string? Description = null,
    string? Link = null,
    Guid? AddedBy = null,
    string? TutorialLink = null,
    IReadOnlyList<string>? GameTypes = null)
{
    /// <summary>The game's page on BoardGameGeek; null for a game not on BGG (FR-012d).</summary>
    public string? BggUrl => BggId is { } id ? $"https://boardgamegeek.com/boardgame/{id}" : null;

    /// <summary>False for a game a host added that is not on BGG: Collection labels it "Not on BGG" (FR-012d).</summary>
    public bool OnBgg => BggId is not null;
}

/// <summary>A search hit; Game is its card details (image, players, time, weight, rating), null when BGG gave none.</summary>
public sealed record GameSearchHitView(int? BggId, string Name, int? Year, GameView? Game = null, ClubInterestView? Interest = null)
{
    /// <summary>At most this many hits come back; type more of the name to narrow it.</summary>
    public const int MaxHits = 10;

    /// <summary>
    /// The hits of any chosen game type (T248), Unclassified matching a game with none; with no choice, every hit.
    /// A hit without its details has no known types, so it is left out once a type is chosen.
    /// </summary>
    public static IReadOnlyList<GameSearchHitView> OfTypes(IReadOnlyList<GameSearchHitView> hits, IReadOnlyCollection<string>? gameTypes) =>
        GameTypes.NormaliseChoices(gameTypes).Count == 0 ? hits : hits.Where(h => h.Game is { } g && GameTypes.Matches(g.GameTypes, gameTypes)).ToList();

    /// <summary>
    /// The hits in the order chosen (<see cref="GameSorts"/>): most wanted (members wanting to play it), by host (its
    /// first owner by name), or A to Z; empty keeps the search's own order: the club's games by name, then BoardGameGeek's other matches.
    /// </summary>
    public static IReadOnlyList<GameSearchHitView> Sorted(IReadOnlyList<GameSearchHitView> hits, string? sort) =>
        string.IsNullOrWhiteSpace(sort) ? hits : GameSorts.Parse(sort) switch
        {
            GameSorts.MostWanted => [.. hits.OrderByDescending(h => h.Interest?.WantToPlay.Count ?? 0).ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)],
            GameSorts.ByHost => [.. hits.OrderBy(h => h.Interest?.Owners.Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault() ?? "\uffff", StringComparer.OrdinalIgnoreCase)
                .ThenBy(h => h.Name, StringComparer.OrdinalIgnoreCase)],
            _ => [.. hits.OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase)],
        };

    public static GameSearchHitView From(GameSearchHit h) => new(h.BggId, h.Name, h.Year, h.Game is { } g ? ToView(g) : null);

    public static GameView ToView(GameDto g) =>
        new(g.Id.Value, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating,
            g.Mechanisms ?? [], g.Description, g.Link, g.AddedBy?.Value, g.TutorialLink, g.GameTypes ?? []);
}

/// <summary>An expansion BGG lists for a game.</summary>
public sealed record ExpansionChoiceView(int BggId, string Name);
