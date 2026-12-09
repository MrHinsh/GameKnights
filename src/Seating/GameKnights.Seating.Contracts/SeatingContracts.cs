using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Seating.Contracts;

public sealed record TableDto(int TableNo, GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, IReadOnlyList<PersonId> Seats);

/// <summary>The organiser's view: draft tables, what members see, and what publishing would warn about.</summary>
public sealed record SeatingDto(
    GameNightId GameNightId,
    IReadOnlyList<TableDto> Draft,
    IReadOnlyList<TableDto>? Published,
    DateTimeOffset? PublishedAt,
    bool HasUnpublishedChanges,
    IReadOnlyList<PersonId> Unseated,
    IReadOnlyList<int> TablesBelowMinimum,
    IReadOnlyList<string>? Warnings = null);

public sealed record PublishResultDto(bool First, IReadOnlyList<PersonId> Changed, IReadOnlyList<PersonId> Unseated, IReadOnlyList<int> TablesBelowMinimum);

public interface ISeatingQueries
{
    /// <summary>The published tables, or null before the first Publish. Drafts are never exposed here.</summary>
    Task<IReadOnlyList<TableDto>?> GetPublishedAsync(GameNightId night, CancellationToken ct);
}

/// <summary>The organiser's seating use cases. Every change is to the draft until Publish (FR-024).</summary>
public interface IArrangeSeating
{
    /// <summary>The draft, with one table per game that runs.</summary>
    Task<Result<SeatingDto>> GetDraftAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>Seat or move a person to a table.</summary>
    Task<Result<SeatingDto>> SeatAsync(GameNightId night, PersonId person, int tableNo, PersonId organiser, CancellationToken ct);
    Task<Result<SeatingDto>> UnseatAsync(GameNightId night, PersonId person, PersonId organiser, CancellationToken ct);
    /// <summary>Change a table's host and player limits (FR-027).</summary>
    Task<Result<SeatingDto>> OverrideTableAsync(GameNightId night, int tableNo, PersonId host, int minPlayers, int maxPlayers, PersonId organiser, CancellationToken ct);
    /// <summary>Show members the draft. Warns about unseated people and short tables; never blocks.</summary>
    Task<Result<PublishResultDto>> PublishAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>Each offered game's points and voters by place, under every strategy (FR-022), and the strategies offered.</summary>
    Task<Result<VotersByGameDto>> GetVotersAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>The organiser decides which offers run (FR-021): one table each; a set table limit caps the number of games.</summary>
    Task<Result<SeatingDto>> SetGamesThatRunAsync(GameNightId night, IReadOnlyList<Guid> offerIds, PersonId organiser, CancellationToken ct);
    /// <summary>Run a table building strategy and take its proposal as the draft (FR-019a); <paramref name="gamesToRun"/> is the organiser's number of games, or null for the strategy to propose one (FR-021).</summary>
    Task<Result<SeatingDto>> BuildAsync(GameNightId night, string strategy, int? gamesToRun, PersonId organiser, CancellationToken ct);
}

/// <summary>A table building strategy the club offers.</summary>
public sealed record StrategyDto(string Name, string DisplayName, string HowItWorks);

/// <summary>One host's offer with its game's points and voters by place (1st, 2nd, 3rd, OK).</summary>
public sealed record OfferPointsDto(
    Guid OfferId, GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, bool Preferred, decimal Points, bool Runs,
    IReadOnlyList<PersonId> First, IReadOnlyList<PersonId> Second, IReadOnlyList<PersonId> Third, IReadOnlyList<PersonId> Ok);

/// <summary>Points and voters by game, the strategies offered and the night's table limit (null when none is set).</summary>
public sealed record VotersByGameDto(
    PointsPerRank Points, int? TableLimit, IReadOnlyList<StrategyDto> Strategies, string DefaultStrategy,
    IReadOnlyList<OfferPointsDto> Offers, IReadOnlyList<VoterBallot> Ballots);

/// <summary>The organiser set the games that run.</summary>
public sealed record GamesThatRunSet(GameNightId GameNightId, IReadOnlyList<GameId> Games, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GamesThatRunSet);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => string.Join(",", Games);
}

/// <summary>A table building strategy drafted the tables.</summary>
public sealed record TablesBuilt(GameNightId GameNightId, string Strategy, int? GamesToRun, int Seed, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TablesBuilt);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => $"{Strategy}, games {GamesToRun?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "proposed"}, seed {Seed}";
}

/// <summary>Tables went public. <see cref="Changed"/> is who to tell: everyone seated the first time, else only those whose seat changed.</summary>
public sealed record TablesPublished(GameNightId GameNightId, bool First, IReadOnlyList<PersonId> Changed, PersonId? Actor)
    : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TablesPublished);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => string.Join(",", Changed);
}

/// <summary>An organiser seated, moved or unseated someone in the draft (null table = unseated).</summary>
public sealed record SeatChanged(GameNightId GameNightId, PersonId PersonId, int? TableNo, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(SeatChanged);
    public string Subject => $"{GameNightId}/{PersonId}";
    public string? Before => null;
    public string? After => TableNo?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unseated";
}

/// <summary>An organiser changed a table's host or player limits.</summary>
public sealed record TableOverridden(GameNightId GameNightId, int TableNo, PersonId Host, int MinPlayers, int MaxPlayers, PersonId? Actor)
    : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TableOverridden);
    public string Subject => $"{GameNightId}/table {TableNo}";
    public string? Before => null;
    public string? After => $"host {Host}, {MinPlayers}-{MaxPlayers} players";
}
