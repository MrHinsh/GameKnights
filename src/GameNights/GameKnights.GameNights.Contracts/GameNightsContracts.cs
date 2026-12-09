using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Contracts;

public enum GameNightStatusDto
{
    Open,
    Cancelled,
    Closed,
}

public sealed record GameNightDto(
    GameNightId Id,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int Tables,
    int Capacity,
    GameNightStatusDto Status,
    bool OpenLinkClosed,
    int Registered);

public sealed record RegistrationDto(PersonId PersonId, DateTimeOffset RegisteredAt, Channel Channel);

/// <summary>What an open-link token resolves to.</summary>
public sealed record OpenLinkTarget(GameNightId GameNightId, bool Closed);

public interface IGameNightQueries
{
    Task<GameNightDto?> GetAsync(GameNightId id, CancellationToken ct);
    /// <summary>The current night of the series: the next one not yet closed or cancelled.</summary>
    Task<GameNightDto?> GetCurrentAsync(CancellationToken ct);
    /// <summary>Every upcoming game night, of every series and one-offs, soonest first (the link's list).</summary>
    Task<IReadOnlyList<GameNightDto>> GetUpcomingAsync(CancellationToken ct);
    Task<IReadOnlyList<RegistrationDto>> GetRegistrationsAsync(GameNightId id, CancellationToken ct);
    /// <summary>Resolve an open link to its game night; refuses replaced or unknown links.</summary>
    Task<Result<OpenLinkTarget>> ResolveOpenLinkAsync(string token, CancellationToken ct);
    Task<string> GetOpenLinkTokenAsync(GameNightId id, CancellationToken ct);
}

public sealed record ScheduleGameNight(DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue, int Tables, int? Capacity);

public interface IScheduleGameNight
{
    Task<Result<GameNightDto>> ScheduleAsync(ScheduleGameNight request, PersonId organiser, CancellationToken ct);
}

public interface IRegister
{
    /// <summary>Register a person. Through the open link only name-only members may be changed.</summary>
    Task<Result<RegistrationDto>> RegisterAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct);
    Task<Result<bool>> WithdrawAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct);
}

public interface IManageOpenLink
{
    Task<Result<string>> ReplaceAsync(GameNightId nightId, PersonId organiser, CancellationToken ct);
    Task<Result<bool>> CloseAsync(GameNightId nightId, PersonId organiser, CancellationToken ct);
}

public sealed record GameNightOpened(
    GameNightId GameNightId,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int Tables,
    int Capacity) : DomainEvent;

public sealed record RegistrationChanged(GameNightId GameNightId, PersonId PersonId, bool Registered, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => Registered ? "Registered" : "Withdrew";
    public string Subject => $"{GameNightId}/{PersonId}";
    public string? Before => null;
    public string? After => Registered ? "registered" : "withdrawn";
}

public sealed record OpenLinkChanged(GameNightId GameNightId, bool Closed, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => Closed ? "OpenLinkClosed" : "OpenLinkReplaced";
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => null;
}

public sealed record GameNightCancelled(GameNightId GameNightId, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GameNightCancelled);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => null;
}

public sealed record GameNightMoved(GameNightId GameNightId, DateOnly From, DateOnly To, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GameNightMoved);
    public string Subject => GameNightId.ToString();
    public string? Before => From.ToString("yyyy-MM-dd");
    public string? After => To.ToString("yyyy-MM-dd");
}

public sealed record GameNightClosed(GameNightId GameNightId) : DomainEvent;
