namespace GameKnights.Library.Contracts;

/// <summary>A game as the API returns it, from the game cache.</summary>
public sealed record GameView(
    Guid Id,
    int BggId,
    string Name,
    string? ImageUrl,
    int MinPlayers,
    int MaxPlayers,
    int? BestPlayers,
    int PlayingTimeMinutes,
    decimal Weight,
    decimal BggRating);

public sealed record GameSearchHitView(int BggId, string Name, int? Year);

/// <summary>An expansion BGG lists for a game.</summary>
public sealed record ExpansionChoiceView(int BggId, string Name);
