using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Library.Contracts;

/// <summary>
/// A game the club has saved. AddOn: BGG lists it as an expansion or accessory, so it is never a game to host.
/// Expansions is null where the game was read without them, as a search does.
/// </summary>
public sealed record GameDto(
    GameId Id,
    int? BggId,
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
    string? Description = null,
    string? Link = null,
    PersonId? AddedBy = null,
    string? TutorialLink = null,
    IReadOnlyList<string>? GameTypes = null,
    bool AddOn = false);

/// <summary>
/// A game not on BGG, as its host describes it (FR-012d): name, player range and playing time; weight, a
/// link and a picture are optional. With no weight, a rule that uses weight does not apply to it.
/// </summary>
public sealed record OwnGameInput(
    string Name, int MinPlayers, int MaxPlayers, int PlayingTimeMinutes, decimal? Weight = null, string? Link = null, string? ImageUrl = null,
    IReadOnlyList<string>? GameTypes = null);

/// <summary>An expansion BGG lists for a game.</summary>
public sealed record ExpansionLinkDto(int BggId, string Name);

/// <summary>One expansion's details from BGG; MaxPlayers is null when BGG gives none.</summary>
public sealed record ExpansionInfoDto(int BggId, string Name, int? MaxPlayers);

/// <summary>A search hit; Game is the club's saved game (null when BGG could not give its details).</summary>
public sealed record GameSearchHit(int? BggId, string Name, int? Year, GameDto? Game = null);

public interface IGameQueries
{
    Task<GameDto?> GetAsync(GameId id, CancellationToken ct);
    Task<IReadOnlyDictionary<GameId, GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct);
    /// <summary>
    /// The weight of each game asked for (from BGG or, for a game not on BGG, from its host), and nothing else of it: 0 when none is
    /// known; a game Library doesn't have is left out.
    /// </summary>
    Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IEnumerable<GameId> ids, CancellationToken ct);
    /// <summary>The name of each game asked for, and nothing else of it; a game Library doesn't have is left out.</summary>
    Task<IReadOnlyDictionary<GameId, string>> GetNamesAsync(IEnumerable<GameId> ids, CancellationToken ct);
    /// <summary>How many BGG games the club has, played or not: those its export holds (FR-053).</summary>
    Task<int> CountGamesAsync(CancellationToken ct);
    /// <summary>Playing-time fit for a given night (warns, never blocks).</summary>
    bool FitsTheNight(GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing);
}

/// <summary>Driving port: every game in the club's library, played or not, by name (the club export, FR-053).</summary>
public interface IListClubGames
{
    Task<IReadOnlyList<GameDto>> GetAllAsync(CancellationToken ct);
}

/// <summary>Driving port: find a game by name or BGG link, among the club's own games and on BGG.</summary>
public interface IFindAGame
{
    /// <summary>
    /// With <paramref name="clubGamesOnly"/>, the club's own saved games, without asking BGG or waiting for it. Without it,
    /// those and BGG's other matches, refused when BGG does not answer. With <paramref name="otherBggGamesOnly"/>, BGG's other
    /// games alone: those that would follow the club's games within the 10, and none for a link to a game the club knows.
    /// Asking for both is refused. Expansions and accessories are never listed.
    /// </summary>
    Task<Result<IReadOnlyList<GameSearchHit>>> SearchAsync(string query, bool clubGamesOnly, bool otherBggGamesOnly, CancellationToken ct);
    /// <summary>The club's saved game with this BGG id, loaded from BGG and saved first when the club does not have it.</summary>
    Task<Result<GameDto>> GetOrFetchAsync(int bggId, CancellationToken ct);
    /// <summary>An expansion's name and player maximum: from the club's saved game when it has one, else from BGG (not saved).</summary>
    Task<Result<ExpansionInfoDto>> GetExpansionAsync(int bggId, CancellationToken ct);
    /// <summary>Save a game that is not on BGG in the club's games, so anyone can nominate it again (FR-012d).</summary>
    Task<Result<GameDto>> AddNotOnBggAsync(OwnGameInput input, PersonId by, CancellationToken ct);
    /// <summary>Its host changes a game not on BGG (FR-012d); refused for a BGG game or anyone else.</summary>
    /// <summary>A host's tutorial link becomes the game's, prefilled on later nominations of it; empty clears it.</summary>
    Task<Result<GameDto>> SetTutorialLinkAsync(GameId id, string? link, CancellationToken ct);
    Task<Result<GameDto>> EditNotOnBggAsync(GameId id, OwnGameInput input, PersonId by, CancellationToken ct);
}

public sealed record GameUpdated(GameId GameId) : DomainEvent;

/// <summary>
/// Driving port: games a club's records carry with their BGG details (the club import), added to the club's saved
/// games without calling BGG. A game already saved is left as it is.
/// </summary>
public interface IRecordGames
{
    /// <summary>The saved game with this BGG id, or null.</summary>
    Task<GameDto?> FindAsync(int bggId, CancellationToken ct);

    /// <summary>Add the game from the details given; Added is false when it was already saved.</summary>
    Task<(GameDto Game, bool Added)> AddAsync(GameReferenceData data, PersonId organiser, CancellationToken ct);
}

/// <summary>
/// Driving port, for the minute worker: load from BGG the saved games BGG has not answered for yet, such as those from a
/// club file. A game is loaded once and never asked for again.
/// </summary>
public interface ILoadImportedGames
{
    /// <summary>Load the next few, in one call to BGG at most. Returns how many BGG answered for.</summary>
    Task<int> LoadNextAsync(CancellationToken ct);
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
