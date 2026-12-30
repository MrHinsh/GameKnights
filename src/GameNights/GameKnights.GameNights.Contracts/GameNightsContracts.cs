using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Contracts;

public enum GameNightStatusDto
{
    Open,
    Cancelled,
    Closed,
}

/// <summary>A night's own details. Who is coming, and how many, is asked for by itself (<see cref="IGameNightQueries.GetRegistrationsAsync(GameNightId, CancellationToken)"/>).</summary>
public sealed record GameNightDto(
    GameNightId Id,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int? Tables,
    int? Capacity,
    GameNightStatusDto Status,
    string? Name = null,
    Guid? SeriesId = null,
    string? WhatsAppNotice = null,
    string? SelectionMode = null,
    string? TableBuilding = null);

public sealed record RegistrationDto(PersonId PersonId, DateTimeOffset RegisteredAt, Channel Channel);

/// <summary>
/// One person on a full night's waiting list (#113, docs/specs/game-nights/README.md), in join order: the first gets the
/// next free place at once while the host call or voting is open. A night whose limit (its Capacity) is removed while neither
/// is open keeps its list until one opens or the list empties.
/// </summary>
public sealed record WaitingListEntryDto(PersonId PersonId, DateTimeOffset AskedAt);

public interface IGameNightQueries
{
    Task<GameNightDto?> GetAsync(GameNightId id, CancellationToken ct);
    /// <summary>The nights among these ids, of any status, in one read; an id that is no night is left out.</summary>
    Task<IReadOnlyDictionary<GameNightId, GameNightDto>> GetManyAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct);
    /// <summary>The current night: the soonest upcoming one, of any series or a one-off.</summary>
    Task<GameNightDto?> GetCurrentAsync(CancellationToken ct);
    /// <summary>Every upcoming game night, of every series and one-offs, soonest first (the link's list).</summary>
    Task<IReadOnlyList<GameNightDto>> GetUpcomingAsync(CancellationToken ct);
    /// <summary>The night, when it is one of the upcoming ones (<see cref="GetUpcomingAsync"/>); null for any other.</summary>
    Task<GameNightDto?> GetUpcomingNightAsync(GameNightId id, CancellationToken ct);
    /// <summary>The person's next night: the soonest upcoming one they are coming to, or else the current night; null when none is coming up.</summary>
    Task<GameNightDto?> GetNextNightOfAsync(PersonId person, CancellationToken ct);
    /// <summary>Every open night, whatever its date (an open night dated before today included), soonest first; for the upgrade steps (#55).</summary>
    Task<IReadOnlyList<GameNightDto>> GetOpenAsync(CancellationToken ct);
    /// <summary>
    /// Every open night, and every cancelled night dated today or later (club time), one-off or series,
    /// soonest first (#117), with the selection mode and table building it was given: the nights Selection and Seating
    /// fix before the club's defaults change.
    /// </summary>
    Task<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>> GetOpenOrRestorableAsync(CancellationToken ct);
    /// <summary>Every game night dated before today (club time), newest first, of any status (Past nights, M111).</summary>
    Task<IReadOnlyList<GameNightDto>> GetPastAsync(CancellationToken ct);

    /// <summary>
    /// A page of the past nights, newest first, by year and cancelled only; page and size as <see cref="Paging"/> has them, and
    /// neither for every night that matches. The years that have past nights, newest first, only when asked for.
    /// </summary>
    Task<(PageSlice<GameNightDto> Nights, IReadOnlyList<int>? Years)> FindPastAsync(
        int? year, bool cancelledOnly, int? page, int? pageSize, bool includeYears, CancellationToken ct);

    /// <summary>The past night held on a date (not cancelled), with the dates of the nights held either side of it; null when there is none.</summary>
    Task<(GameNightDto Night, DateOnly? Previous, DateOnly? Next)?> GetPastNightAsync(DateOnly date, CancellationToken ct);

    /// <summary>The last past night held (not cancelled); null when there is none.</summary>
    Task<GameNightDto?> GetLastNightAsync(CancellationToken ct);

    /// <summary>How many nights the club has held, with its nights to come that are in no running series; a running series' nights to come are the series'.</summary>
    Task<int> CountNightsAsync(CancellationToken ct);

    /// <summary>How many series the club is running; ended ones don't count.</summary>
    Task<int> CountSeriesAsync(CancellationToken ct);

    /// <summary>The series' name; null when there is no such series.</summary>
    Task<string?> GetSeriesNameAsync(Guid series, CancellationToken ct);

    /// <summary>
    /// Every series the club has, running ones first, then by name; ended ones included. It does not give a series' next
    /// night: that needs the nights read too, and what asks here never shows it. <see cref="IScheduleNights.ListSeriesAsync"/> gives it.
    /// </summary>
    Task<IReadOnlyList<GameNightSeriesSummaryDto>> GetAllSeriesAsync(CancellationToken ct);

    /// <summary>Who is coming to the night, first to sign up first.</summary>
    Task<IReadOnlyList<RegistrationDto>> GetRegistrationsAsync(GameNightId id, CancellationToken ct);

    /// <summary>The same for each of these nights, in one query; every night asked for is in the answer.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<RegistrationDto>>> GetRegistrationsAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct);

    /// <summary>How many people are coming to the night.</summary>
    Task<int> CountRegistrationsAsync(GameNightId id, CancellationToken ct);

    /// <summary>Whether this one person is coming to the night.</summary>
    Task<bool> IsRegisteredAsync(GameNightId id, PersonId person, CancellationToken ct);

    /// <summary>
    /// When each person last withdrew from the night, for the withdrawals other modules have not all heard of yet
    /// (<see cref="RegistrationChanged"/> still to be delivered); empty once they have. A person who came back since is in it too:
    /// what a module keeps for them from before that time goes, whenever the event arrives (#113, FR-022). Ask this before
    /// reading what you keep, so an event that arrives in between is never missed.
    /// </summary>
    Task<IReadOnlyDictionary<PersonId, DateTimeOffset>> GetWithdrawalsOnTheirWayAsync(GameNightId id, CancellationToken ct);

    /// <summary>The same for each of these nights, in one query; every night asked for is in the answer.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyDictionary<PersonId, DateTimeOffset>>> GetWithdrawalsOnTheirWayAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct);

    /// <summary>The night's waiting list (#113), in join order; empty unless the night has, or had, a limit.</summary>
    Task<IReadOnlyList<WaitingListEntryDto>> GetWaitingListAsync(GameNightId id, CancellationToken ct);

    /// <summary>The same for each of these nights, in one query; every night asked for is in the answer.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<WaitingListEntryDto>>> GetWaitingListAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct);

    /// <summary>
    /// How many game nights, not cancelled, each person is registered for up to and including the date (FR-022b),
    /// counted in the database for everyone at once.
    /// </summary>
    Task<IReadOnlyDictionary<PersonId, int>> CountNightsRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct);

    /// <summary>
    /// The date of the last game night, not cancelled, up to and including the date that each person was registered
    /// for ("last came", board 17d). A person who never came has no entry.
    /// </summary>
    Task<IReadOnlyDictionary<PersonId, DateOnly>> LastNightRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct);

    /// <summary>The club's phase schedule, GameNights' own (#117), as <see cref="PhaseRules"/> text; empty when none is set.</summary>
    Task<string> GetClubPhaseScheduleAsync(CancellationToken ct) => Task.FromResult("");
}

/// <summary>Set the club's phase schedule (#117); organisers only. Refuses a phase the club's selection mode doesn't declare, and reminders Club settings has always refused.</summary>
public interface ISetClubPhaseSchedule
{
    Task<Result<string>> SetAsync(string schedule, PersonId organiser, CancellationToken ct);
}

/// <summary>Schedule a night; a series id (and its name) makes it one of that series' nights.</summary>
public sealed record ScheduleGameNight(
    DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue, int? Tables, int? Capacity, Guid? SeriesId = null, string? Name = null);

public interface IScheduleGameNight
{
    Task<Result<GameNightDto>> ScheduleAsync(ScheduleGameNight request, PersonId organiser, CancellationToken ct);
}

public interface IRegister
{
    /// <summary>Register a person. Through the club link only name-only members may be changed.</summary>
    Task<Result<RegistrationDto>> RegisterAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct);
    /// <summary>A participant gives up their place (the first person waiting gets it at once), or someone waiting leaves the list.</summary>
    /// <param name="refusal">
    /// A reason to refuse that another module knows, asked in the same turn as the withdrawal: what it reads can't change before
    /// the withdrawal is saved. It only reads.
    /// </param>
    Task<Result<bool>> WithdrawAsync(
        GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct, Func<CancellationToken, Task<Refusal?>>? refusal = null);

    /// <summary>Join the end of a full night's waiting list (#113): <c>night-has-room</c>, <c>already-registered</c>, <c>already-waiting</c>, <c>night-not-open</c>.</summary>
    Task<Result<WaitingListEntryDto>> WaitForPlaceAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct);
}

/// <summary>
/// Whether any of a night's phases is open (#113, FR-008): the first person waiting moves up only while games are being
/// offered or picked. Selection, which owns the phases, provides it.
/// </summary>
public interface INightPhaseState
{
    Task<bool> IsAnyPhaseOpenAsync(GameNightId nightId, CancellationToken ct);
}

/// <summary>
/// Whether a night has a place for a person (#113, FR-008). Selection asks before it takes an offer to host from someone
/// who isn't coming, so a refused offer saves nothing.
/// </summary>
public interface INightPlaces
{
    /// <summary>Null when the person is coming or could sign up now; otherwise the same refusal signing up gets: <c>night-full</c> when it has no room, else <c>already-waiting</c> for someone on the waiting list, or <c>people-waiting</c> when its room is kept for other people waiting.</summary>
    Task<Refusal?> NoPlaceForAsync(GameNightId nightId, PersonId person, CancellationToken ct);
}

/// <summary>
/// The last place went between a person's offer to host and their sign-up (#113, FR-008): they are not coming, so
/// Selection takes their games back off the night. <paramref name="Reason"/> is the refusal's code: <c>night-full</c>,
/// <c>already-waiting</c> or <c>people-waiting</c>.
/// </summary>
public sealed record HostRegistrationRefused(GameNightId GameNightId, PersonId Host, string Reason) : DomainEvent;

public sealed record GameNightOpened(
    GameNightId GameNightId,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int? Tables,
    int? Capacity,
    IReadOnlyList<PhaseTimesDto>? Phases = null,
    Guid? SeriesId = null) : DomainEvent;

public sealed record RegistrationChanged(GameNightId GameNightId, PersonId PersonId, bool Registered, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => Registered ? "Registered" : "Withdrew";
    public string Subject => $"{GameNightId}/{PersonId}";
    public string? Before => null;
    public string? After => Registered ? "registered" : "withdrawn";
}

/// <summary>Whether someone went on a night's waiting list or came off it (#113).</summary>
public enum WaitingListChange
{
    Joined,
    Left,
}

/// <summary>Why someone came off a night's waiting list (#113). Going on it has no reason.</summary>
public enum WaitingListReason
{
    /// <summary>They left the list themselves.</summary>
    Stopped,
    /// <summary>An organiser took them off the list.</summary>
    TakenOff,
    /// <summary>A place on the night was free and it is now theirs: they are coming.</summary>
    GotPlace,
}

/// <summary>
/// Someone went on a night's waiting list or came off it (#113), saved with the change. <paramref name="Reason"/> says why
/// they came off it, and is null when they went on it. <see cref="Channel.Proxy"/> when an organiser did it for them. Someone who is given a place is audited by their <see cref="RegistrationChanged"/>
/// alone; Notifications tells them by email and in the browser, as they chose.
/// </summary>
public sealed record WaitingListChanged(
    GameNightId GameNightId, PersonId PersonId, WaitingListChange Change, WaitingListReason? Reason, PersonId? Actor, Channel Channel)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(WaitingListChanged);
    public string Subject => $"{GameNightId}/{PersonId}";
    public string? Before => null;
    public string? After => (Change, Reason, Channel) switch
    {
        (WaitingListChange.Joined, _, Channel.Proxy) => "added to the waiting list by an organiser",
        (WaitingListChange.Joined, _, _) => "joined the waiting list",
        (_, WaitingListReason.GotPlace, _) => "given a place from the waiting list",
        (_, WaitingListReason.TakenOff, _) => "taken off the waiting list by an organiser",
        _ => "left the waiting list",
    };
    public bool Audited => Reason != WaitingListReason.GotPlace;
}

public sealed record GameNightCancelled(GameNightId GameNightId, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GameNightCancelled);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => null;
}

/// <summary>A night cancelled by skipping its date is back on, because the date was unskipped.</summary>
public sealed record GameNightRestored(GameNightId GameNightId, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GameNightRestored);
    public string Subject => GameNightId.ToString();
    public string? Before => "cancelled";
    public string? After => "open";
}

public sealed record GameNightMoved(GameNightId GameNightId, DateOnly From, DateOnly To, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GameNightMoved);
    public string Subject => GameNightId.ToString();
    public string? Before => From.ToString("yyyy-MM-dd");
    public string? After => To.ToString("yyyy-MM-dd");
}

/// <summary>An open night's venue, closing time, attendee limit or table limit changed (M50).</summary>
public sealed record GameNightChanged(GameNightId GameNightId, string BeforeText, string AfterText, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GameNightChanged);
    public string Subject => GameNightId.ToString();
    public string? Before => BeforeText;
    public string? After => AfterText;
}

public sealed record GameNightClosed(GameNightId GameNightId) : DomainEvent;
