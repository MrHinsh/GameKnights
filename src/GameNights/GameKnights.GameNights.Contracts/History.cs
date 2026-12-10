using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Contracts;

/// <summary>A night that already happened, as a club's records give it: when, where and who came, and the series it was part of, if any.</summary>
public sealed record PastNight(
    DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue, int Tables, IReadOnlyList<PersonId> Attendees,
    Guid? SeriesId = null, string? Name = null);

/// <summary>
/// Driving port: a club's history (the club import). A past night is written straight as a closed night
/// with its registrations: no phases open, nobody is told, and only organisers may do it.
/// </summary>
public interface IRecordPastNights
{
    /// <summary>The nights on a date, of any status.</summary>
    Task<IReadOnlyList<GameNightDto>> GetOnDateAsync(DateOnly date, CancellationToken ct);

    /// <summary>Record a closed night before today; refused when a night already exists on that date.</summary>
    Task<Result<GameNightDto>> RecordAsync(PastNight past, PersonId organiser, CancellationToken ct);
}

/// <summary>A past night was brought in by an import. Audited.</summary>
public sealed record PastNightRecorded(GameNightId GameNightId, DateOnly Date, int Attendees, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.Import;
    public string Action => nameof(PastNightRecorded);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => $"{Date:yyyy-MM-dd}, {Attendees} attended";
}
