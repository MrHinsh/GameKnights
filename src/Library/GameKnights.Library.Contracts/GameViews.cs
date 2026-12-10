namespace GameKnights.Library.Contracts;

/// <summary>A game as the API returns it, from the game cache.</summary>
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
    string? TutorialLink = null)
{
    /// <summary>The game's page on BoardGameGeek; null for a game not on BGG (FR-012d).</summary>
    public string? BggUrl => BggId is { } id ? $"https://boardgamegeek.com/boardgame/{id}" : null;

    /// <summary>False for a game a host added that is not on BGG: its card says "Not on BGG" (FR-012d).</summary>
    public bool OnBgg => BggId is not null;
}

/// <summary>A search hit; Game is its card details (image, players, time, weight, rating), null when BGG gave none.</summary>
public sealed record GameSearchHitView(int? BggId, string Name, int? Year, GameView? Game = null, ClubInterestView? Interest = null)
{
    /// <summary>At most this many hits come back; type more of the name to narrow it.</summary>
    public const int MaxHits = 10;

    public static GameSearchHitView From(GameSearchHit h) => new(h.BggId, h.Name, h.Year, h.Game is { } g ? ToView(g) : null);

    public static GameView ToView(GameDto g) =>
        new(g.Id.Value, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating,
            g.Mechanisms ?? [], g.Description, g.Link, g.AddedBy?.Value, g.TutorialLink);
}

/// <summary>An expansion BGG lists for a game.</summary>
public sealed record ExpansionChoiceView(int BggId, string Name);
