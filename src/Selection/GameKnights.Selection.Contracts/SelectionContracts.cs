using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Contracts;

public enum PhaseKindDto
{
    HostCall,
    Voting,
}

public enum PhaseStateDto
{
    Pending,
    Open,
    Closed,
}

/// <summary>A phase; an empty OpensAt waits for the phase before it, an empty ClosesAt closes when the organiser closes it.</summary>
public sealed record PhaseDto(PhaseKindDto Kind, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, PhaseStateDto State, bool Locked);

/// <summary>An expansion a host brings: from BGG (with its id) or free text.</summary>
public sealed record ExpansionDto(int? BggId, string Name, int? MaxPlayers);

public sealed record OfferedHostDto(Guid NominationId, PersonId Host, bool Preferred, int MinPlayers, int MaxPlayers, IReadOnlyList<ExpansionDto> Expansions);

/// <summary>An offered game with the number of participants who ranked it (counts, never names).</summary>
public sealed record OfferedGameDto(GameId GameId, IReadOnlyList<OfferedHostDto> Hosts, int RankedCount);

public sealed record BallotDto(PersonId PersonId, IReadOnlyList<GameId> Ranks, IReadOnlyList<GameId> Ok, IReadOnlyList<GameId> No, Channel Channel, bool IsProxy, DateTimeOffset UpdatedAt);

public sealed record GameScoreDto(GameId GameId, decimal Score, int Supporters, bool Elected, int? ElectedInRound);

public sealed record ScoreSheetDto(string Method, IReadOnlyList<GameScoreDto> Games);

public sealed record RunningGameDto(GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers);

public interface ISelectionQueries
{
    Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct);
    Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct);
    Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct);
    /// <summary>Every ballot. Organisers and Seating only: votes are private to the voter and organisers.</summary>
    Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct);
    Task<ScoreSheetDto> GetScoreSheetAsync(GameNightId night, CancellationToken ct);
    /// <summary>The games that run, once chosen; empty before.</summary>
    Task<IReadOnlyList<RunningGameDto>> GetGamesThatRunAsync(GameNightId night, CancellationToken ct);
}

public interface IRankOfferedGames
{
    Task<Result<BallotDto>> CastAsync(
        GameNightId nightId, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlyList<GameId> no,
        PersonId? actor, Channel channel, CancellationToken ct);
}

public sealed record NominateRequest(GameNightId NightId, GameId GameId, bool Preferred, int? MinPlayers, int? MaxPlayers);

public interface INominate
{
    Task<Result<OfferedHostDto>> NominateAsync(NominateRequest request, PersonId host, CancellationToken ct);
    Task<Result<bool>> WithdrawAsync(GameNightId nightId, Guid nominationId, PersonId actor, CancellationToken ct);
    Task<Result<bool>> MarkPreferredAsync(GameNightId nightId, Guid nominationId, PersonId host, CancellationToken ct);
    /// <summary>Set the player range (FR-037): the host or an organiser.</summary>
    Task<Result<OfferedHostDto>> SetPlayersAsync(GameNightId nightId, Guid nominationId, int minPlayers, int maxPlayers, PersonId actor, CancellationToken ct);
    Task<Result<OfferedHostDto>> AddExpansionAsync(GameNightId nightId, Guid nominationId, ExpansionDto expansion, PersonId actor, CancellationToken ct);
    Task<Result<OfferedHostDto>> RemoveExpansionAsync(GameNightId nightId, Guid nominationId, string name, PersonId actor, CancellationToken ct);
}

public interface IControlPhases
{
    Task<Result<PhaseDto>> CloseAsync(GameNightId nightId, PhaseKindDto kind, PersonId organiser, CancellationToken ct);
    /// <summary>A new close time, or (null) until the organiser closes it.</summary>
    Task<Result<PhaseDto>> ExtendAsync(GameNightId nightId, PhaseKindDto kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct);
    /// <summary>Reopen until a time, or (null) until the organiser closes it again.</summary>
    Task<Result<PhaseDto>> ReopenAsync(GameNightId nightId, PhaseKindDto kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct);
    /// <summary>Open a phase that has not opened yet, now.</summary>
    Task<Result<PhaseDto>> OpenAsync(GameNightId nightId, PhaseKindDto kind, PersonId organiser, CancellationToken ct);
}

public interface IChooseGamesThatRun
{
    /// <summary>Score the votes and decide the games that run; publishes GamesChosen.</summary>
    Task<Result<IReadOnlyList<RunningGameDto>>> ChooseAsync(GameNightId nightId, PersonId organiser, CancellationToken ct);
}

public interface IAdvanceDuePhases
{
    /// <summary>Open and close whatever is due. Safe to run twice.</summary>
    Task<int> AdvanceAsync(CancellationToken ct);
}

public sealed record PhaseOpened(GameNightId GameNightId, PhaseKindDto Kind, DateTimeOffset? ClosesAt) : DomainEvent;

public sealed record PhaseClosingSoon(GameNightId GameNightId, PhaseKindDto Kind, DateTimeOffset ClosesAt) : DomainEvent;

public sealed record PhaseClosed(GameNightId GameNightId, PhaseKindDto Kind) : DomainEvent;

public sealed record PhaseChanged(GameNightId GameNightId, PhaseKindDto Kind, string Change, DateTimeOffset? ClosesAt, PersonId? Actor)
    : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => $"Phase{Change}";
    public string Subject => $"{GameNightId}/{Kind}";
    public string? Before => null;
    public string? After => ClosesAt?.ToString("O") ?? "closes by hand";
}

public sealed record GamesOffered(GameNightId GameNightId, GameId GameId, PersonId Host) : DomainEvent;

public sealed record NominationWithdrawn(GameNightId GameNightId, GameId GameId, PersonId Host, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(NominationWithdrawn);
    public string Subject => $"{GameNightId}/{GameId}";
    public string? Before => Host.ToString();
    public string? After => null;
}

/// <summary>A nomination's player range or expansions changed.</summary>
public sealed record NominationChanged(GameNightId GameNightId, GameId GameId, PersonId Host, PersonId? Actor, string Change)
    : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(NominationChanged);
    public string Subject => $"{GameNightId}/{GameId}";
    public string? Before => null;
    public string? After => Change;
}

public sealed record VotesChanged(GameNightId GameNightId, PersonId PersonId, PersonId? Actor, Channel Channel, string Ballot)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(VotesChanged);
    public string Subject => $"{GameNightId}/{PersonId}";
    public string? Before => null;
    public string? After => Ballot;
}

public sealed record GamesChosen(GameNightId GameNightId, IReadOnlyList<RunningGameDto> Games, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GamesChosen);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => string.Join(",", Games.Select(g => g.GameId));
}
