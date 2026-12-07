using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;

namespace BoardGameClub.Games.Contracts;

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
    decimal BggRating);

public sealed record GameSearchHit(int BggId, string Name, int? Year, GameId? CachedId);

public interface IGameQueries
{
    Task<GameDto?> GetAsync(GameId id, CancellationToken ct);
    Task<IReadOnlyDictionary<GameId, GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct);
    /// <summary>Playing-time fit for a given night (warns, never blocks).</summary>
    bool FitsTheNight(GameDto game, int teachAllowanceMinutes, TimeOnly start, TimeOnly closing);
}

/// <summary>Driving port: find a game by name or BGG link; cache first, then BGG.</summary>
public interface IFindAGame
{
    Task<Result<IReadOnlyList<GameSearchHit>>> SearchAsync(string query, CancellationToken ct);
    /// <summary>Make sure a BGG game is in the cache and return it.</summary>
    Task<Result<GameDto>> GetOrFetchAsync(int bggId, CancellationToken ct);
}

public sealed record GameUpdated(GameId GameId) : DomainEvent;
