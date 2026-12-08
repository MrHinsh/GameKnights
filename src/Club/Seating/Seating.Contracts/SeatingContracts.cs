using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;

namespace BoardGameClub.Seating.Contracts;

public sealed record TableDto(int TableNo, GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, IReadOnlyList<PersonId> Seats);

/// <summary>The organiser's view: draft tables, what members see, and what publishing would warn about.</summary>
public sealed record SeatingDto(
    GameNightId GameNightId,
    IReadOnlyList<TableDto> Draft,
    IReadOnlyList<TableDto>? Published,
    DateTimeOffset? PublishedAt,
    bool HasUnpublishedChanges,
    IReadOnlyList<PersonId> Unseated,
    IReadOnlyList<int> TablesBelowMinimum);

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
