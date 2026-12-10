using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Library.Contracts;

public sealed record GameDto(
    GameId Id,
    int BggId,
    string Name,
    string? ImageUrl,
    int MinPlayers,
    int MaxPlayers,
    int? BestPlayers,
    int PlayingTimeMinutes,
    decimal Weight,
    decimal BggRating,
    IReadOnlyList<ExpansionLinkDto>? Expansions = null,
    IReadOnlyList<string>? Mechanisms = null,
    string? Description = null);

/// <summary>An expansion BGG lists for a game.</summary>
public sealed record ExpansionLinkDto(int BggId, string Name);

/// <summary>One expansion's details from BGG; MaxPlayers is null when BGG gives none.</summary>
public sealed record ExpansionInfoDto(int BggId, string Name, int? MaxPlayers);

/// <summary>A search hit; Game carries its cached BGG details (null when BGG could not give them).</summary>
public sealed record GameSearchHit(int BggId, string Name, int? Year, GameId? CachedId, GameDto? Game = null);

public interface IGameQueries
{
    Task<GameDto?> GetAsync(GameId id, CancellationToken ct);
    Task<IReadOnlyDictionary<GameId, GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct);
    /// <summary>Playing-time fit for a given night (warns, never blocks).</summary>
    bool FitsTheNight(GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing);
}

/// <summary>Driving port: find a game by name or BGG link; cache first, then BGG.</summary>
public interface IFindAGame
{
    Task<Result<IReadOnlyList<GameSearchHit>>> SearchAsync(string query, CancellationToken ct);
    /// <summary>Make sure a BGG game is in the cache and return it.</summary>
    Task<Result<GameDto>> GetOrFetchAsync(int bggId, CancellationToken ct);
    /// <summary>An expansion's name and player maximum, from BGG (not cached).</summary>
    Task<Result<ExpansionInfoDto>> GetExpansionAsync(int bggId, CancellationToken ct);
}

public sealed record GameUpdated(GameId GameId) : DomainEvent;

/// <summary>
/// Driving port: games a club's records carry with their BGG details (the club import), added to the
/// cache without calling BGG. A game already cached is left as it is.
/// </summary>
public interface IRecordGames
{
    /// <summary>The cached game with this BGG id, or null.</summary>
    Task<GameDto?> FindAsync(int bggId, CancellationToken ct);

    /// <summary>Add the game from the details given; Added is false when it was already cached.</summary>
    Task<(GameDto Game, bool Added)> AddAsync(GameReferenceData data, PersonId organiser, CancellationToken ct);
}

/// <summary>A game was added to the library by an import. Audited.</summary>
public sealed record GameImported(GameId GameId, int BggId, string Name, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.Import;
    public string Action => nameof(GameImported);
    public string Subject => GameId.ToString();
    public string? Before => null;
    public string? After => $"{Name} (BGG {BggId})";
}
