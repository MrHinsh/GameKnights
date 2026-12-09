using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Seating.Contracts;

/// <summary>One table as it ran on a past night: the game, its host and everyone seated (the host first).</summary>
public sealed record PastTable(GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, IReadOnlyList<PersonId> Seats);

/// <summary>
/// Driving port: a past night's tables (the club import), written straight as the published tables.
/// Nobody is told; only organisers may do it; a night that already has tables keeps them.
/// </summary>
public interface IRecordPastTables
{
    Task<Result<IReadOnlyList<TableDto>>> RecordAsync(GameNightId night, IReadOnlyList<PastTable> tables, PersonId organiser, CancellationToken ct);
}

/// <summary>A past night's tables were brought in by an import. Audited.</summary>
public sealed record PastTablesRecorded(GameNightId GameNightId, int Tables, int Seated, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.Import;
    public string Action => nameof(PastTablesRecorded);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => $"{Tables} tables, {Seated} seated";
}
