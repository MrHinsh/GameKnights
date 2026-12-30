using System.Linq.Expressions;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Application;


public interface IGameNightRepository
{
    Task<GameNight?> GetAsync(GameNightId id, CancellationToken ct);
    /// <summary>The soonest open night from today on. A read that gives a <see cref="GameNightDto"/> loads the night's own details, never its people.</summary>
    Task<GameNightDto?> GetCurrentAsync(DateOnly today, CancellationToken ct);
    /// <summary>The night, when it is open and dated today or later; null otherwise.</summary>
    Task<GameNightDto?> GetUpcomingNightAsync(GameNightId id, DateOnly today, CancellationToken ct);
    /// <summary>The soonest open night from today on that the person is coming to, or else the soonest of all.</summary>
    Task<GameNightDto?> GetNextNightOfAsync(PersonId person, DateOnly today, CancellationToken ct);
    /// <summary>Every open night, whatever its date, soonest first.</summary>
    Task<IReadOnlyList<GameNightDto>> GetOpenAsync(CancellationToken ct);
    /// <summary>Every open night from the date on, soonest first.</summary>
    Task<IReadOnlyList<GameNightDto>> GetOpenAsync(DateOnly from, CancellationToken ct);
    /// <summary>
    /// Every open night, and every cancelled night dated today or later, one-off or series, soonest first: its id and the
    /// selection mode and table building it was given, read without the rest of the night.
    /// </summary>
    Task<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>> GetOpenOrRestorableAsync(DateOnly today, CancellationToken ct);
    /// <summary>Every night dated before the day, of any status.</summary>
    Task<IReadOnlyList<GameNightDto>> GetBeforeAsync(DateOnly day, CancellationToken ct);
    /// <summary>The nights among these ids, of any status, in one read.</summary>
    Task<IReadOnlyList<GameNightDto>> GetManyAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct);
    /// <summary>Every game night, past or coming, with a registration for the person.</summary>
    Task<IReadOnlyList<GameNight>> GetWithPersonAsync(PersonId person, CancellationToken ct);
    /// <summary>A page of the nights dated before the day, newest first; the years that have any only when asked for. Reads no other night.</summary>
    Task<(PageSlice<GameNightDto> Nights, IReadOnlyList<int>? Years)> FindPastAsync(
        DateOnly before, int? year, bool cancelledOnly, int? page, int? pageSize, bool includeYears, CancellationToken ct);
    /// <summary>The night held on the date, when that is before the day, with the dates of the nights held either side; null for none.</summary>
    Task<(GameNightDto Night, DateOnly? Previous, DateOnly? Next)?> GetPastNightAsync(DateOnly date, DateOnly before, CancellationToken ct);
    /// <summary>The last night held before the day; null for none.</summary>
    Task<GameNightDto?> GetLastNightAsync(DateOnly before, CancellationToken ct);
    /// <summary>How many nights were held before today, with the open nights from today on that are in no running series.</summary>
    Task<int> CountNightsAsync(DateOnly today, CancellationToken ct);
    /// <summary>How many series have not ended.</summary>
    Task<int> CountSeriesAsync(CancellationToken ct);
    /// <summary>The series' name; null when there is no such series.</summary>
    Task<string?> GetSeriesNameAsync(Guid series, CancellationToken ct);
    /// <summary>Who is coming to each night, as signed up; a night with nobody is left out.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Registration>>> GetRegistrationsAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct);
    /// <summary>How many people are coming to the night.</summary>
    Task<int> CountRegistrationsAsync(GameNightId id, CancellationToken ct);
    /// <summary>Whether the person is coming to the night.</summary>
    Task<bool> IsRegisteredAsync(GameNightId id, PersonId person, CancellationToken ct);
    /// <summary>Who is waiting for each night, in no order; a night with nobody is left out.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<WaitingListEntry>>> GetWaitingListAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct);
    /// <summary>For each of these people coming to a night, not cancelled, up to and including the date: how many. Someone who never came is left out.</summary>
    Task<IReadOnlyDictionary<PersonId, int>> CountNightsRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct);
    /// <summary>The same nights: the date of each person's last one.</summary>
    Task<IReadOnlyDictionary<PersonId, DateOnly>> LastNightRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct);
    /// <summary>Each series' earliest open night from the date on, by series; a series with none is left out.</summary>
    Task<IReadOnlyDictionary<Guid, DateOnly>> GetNextOpenNightDatesAsync(DateOnly from, CancellationToken ct);
    void Add(GameNight night);
    /// <summary>Every night on a date, of any status.</summary>
    Task<IReadOnlyList<GameNightDto>> GetOnDateAsync(DateOnly date, CancellationToken ct);
    /// <summary>Every night of a series, of any status.</summary>
    Task<IReadOnlyList<GameNight>> GetOfSeriesAsync(Guid seriesId, CancellationToken ct);
    Task<IReadOnlyList<GameNightSeries>> GetSeriesAsync(CancellationToken ct);
    Task<GameNightSeries?> GetSeriesAsync(Guid id, CancellationToken ct);
    void AddSeries(GameNightSeries series);
    /// <summary>The club's phase schedule (#117); null until one is set or copied.</summary>
    Task<ClubPhaseSchedule?> GetClubPhaseScheduleAsync(CancellationToken ct);
    void AddClubPhaseSchedule(ClubPhaseSchedule schedule);
    IOutbox Outbox { get; }
    /// <summary>The saved sign-ups and withdrawals still to be delivered to every module, oldest first.</summary>
    Task<IReadOnlyList<RegistrationChanged>> GetUndeliveredRegistrationChangesAsync(CancellationToken ct);
    /// <summary>
    /// Loads, checks and saves as one change, in its turn: requests that arrive together are each decided on what the one
    /// before saved. The change loads what it needs itself.
    /// </summary>
    Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

public static class GameNightMap
{
    /// <summary>A night's own details, for a query to select: the same for a night read and one just changed.</summary>
    public static readonly Expression<Func<GameNight, GameNightDto>> Details = n => new GameNightDto(
        n.Id, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Tables, n.Capacity,
        n.Status == GameNightStatus.Cancelled ? GameNightStatusDto.Cancelled : n.Status == GameNightStatus.Closed ? GameNightStatusDto.Closed : GameNightStatusDto.Open,
        n.Name, n.SeriesId, null, n.SelectionMode, n.TableBuilding);

    private static readonly Func<GameNight, GameNightDto> DetailsOf = Details.Compile();

    public static GameNightDto ToDto(this GameNight n) => DetailsOf(n);

    public static RegistrationDto ToDto(this Registration r) => new(r.PersonId, r.RegisteredAt, r.Channel);
}

/// <summary>Who may change a registration, decided once for every GameNights use case.</summary>
internal static class Permissions
{
    public static async Task<(bool IsOrganiser, Refusal? Refusal)> CheckAsync(
        IPeopleQueries people, IMembershipQueries membership, PersonId target, PersonId? actor, Channel channel, CancellationToken ct)
    {
        // Nobody, an organiser included, signs up or votes for a person the club doesn't know.
        var person = await people.GetAsync(target, ct);
        if (person is null)
        {
            return (false, Refuse.NotFound("person-not-found", "We don't know that person."));
        }

        if (actor is { } a && await membership.GetRoleAsync(a, ct) == RoleDto.Organiser)
        {
            return (true, null);
        }

        if (channel == Channel.OpenLink)
        {
            // Account holders' entries change only when they sign in, or by an organiser.
            return person.Kind == PersonKindDto.Account
                ? (false, Refuse.Forbidden("account-holder", $"{person.DisplayName} has an account, so they need to sign in to change this."))
                : (false, null);
        }

        return actor == target ? (false, null) : (false, Refuse.Forbidden("not-yours", "You can only change your own entries."));
    }
}

public sealed class ScheduleGameNightUseCase(IGameNightRepository nights, IMembershipQueries membership, TimeProvider clock) : IScheduleGameNight
{
    public async Task<Result<GameNightDto>> ScheduleAsync(ScheduleGameNight request, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can schedule game nights.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        // No capacity unless one was asked for or the club set one: nobody is turned away by default (FR-011).
        var night = NightOpener.Open(nights, settings, PhaseSchedule.Parse(await ClubSchedule.TextAsync(nights, ct)), request.Date, request.StartTime,
            request.ClosingTime, request.Venue, request.Tables, request.Capacity ?? settings.Capacity, request.SeriesId, request.Name, clock.GetUtcNow());
        await nights.SaveAsync(ct);
        return Result<GameNightDto>.Ok(night.ToDto());
    }
}

/// <summary>Opens a night and announces it with its phase times, so Selection sets up its phases (FR-009).</summary>
internal static class NightOpener
{
    public static GameNight Open(
        IGameNightRepository nights, ClubSettingsDto settings, PhaseSchedule schedule, DateOnly date, TimeOnly start, TimeOnly closing,
        string venue, int? tables, int? capacity, Guid? seriesId, string? name, DateTimeOffset now,
        string? selectionMode = null, string? tableBuilding = null)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var phases = schedule.For(date, start, zone);
        var night = GameNight.Schedule(date, start, closing, venue, tables, capacity, seriesId, name,
            selectionMode, tableBuilding);
        nights.Add(night);
        nights.Outbox.Add(new GameNightOpened(night.Id, night.Date, night.StartTime, night.ClosingTime, night.Venue, night.Tables, night.Capacity,
            phases.ToList(), seriesId) { OccurredAt = now });
        return night;
    }
}
/// <summary>
/// Signs up a host who nominated a game (FR-012, US1 scenario 4). Hosts count towards the limit like everyone else
/// (FR-008): refused as any sign-up is when there is no place for them, unless an organiser offered the game for them.
/// </summary>
public interface ISignUpHost
{
    Task<Result<RegistrationDto>> SignUpHostAsync(GameNightId nightId, PersonId host, Channel channel, bool byOrganiser, CancellationToken ct);
}

/// <summary>Whether a person can take a place on a night themself, for Selection to ask before it takes their offer to host (#113, FR-008).</summary>
public sealed class NightPlaces(IGameNightRepository nights) : INightPlaces
{
    public async Task<Refusal?> NoPlaceForAsync(GameNightId nightId, PersonId person, CancellationToken ct) =>
        (await nights.GetAsync(nightId, ct))?.NoPlaceFor(person);
}

public sealed class RegisterUseCase(IGameNightRepository nights, IPeopleQueries people, IMembershipQueries membership, TimeProvider clock, INightPhaseState? phases = null) : IRegister, ISignUpHost
{
    public Task<Result<RegistrationDto>> SignUpHostAsync(GameNightId nightId, PersonId host, Channel channel, bool byOrganiser, CancellationToken ct) =>
        nights.InTurnAsync(() => SignUpHostInTurnAsync(nightId, host, channel, byOrganiser, ct), ct);

    private async Task<Result<RegistrationDto>> SignUpHostInTurnAsync(GameNightId nightId, PersonId host, Channel channel, bool byOrganiser, CancellationToken ct)
    {
        if (await nights.GetAsync(nightId, ct) is not { } night)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        var wasWaiting = night.IsWaiting(host);
        var result = night.Register(host, channel, clock.GetUtcNow(), byOrganiser);
        if (!result.IsSuccess)
        {
            return result.Refusal!;
        }

        nights.Outbox.Add(new RegistrationChanged(night.Id, host, true, host, result.Value!.Channel) { OccurredAt = clock.GetUtcNow() });
        SayGotPlace(wasWaiting, night, host, null, result.Value.Channel);
        await nights.SaveAsync(ct);
        return Result<RegistrationDto>.Ok(result.Value.ToDto());
    }

    public Task<Result<RegistrationDto>> RegisterAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct) =>
        nights.InTurnAsync(() => RegisterInTurnAsync(nightId, person, actor, channel, ct), ct);

    private async Task<Result<RegistrationDto>> RegisterInTurnAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        var (isOrganiser, refused) = await Permissions.CheckAsync(people, membership, person, actor, channel, ct);
        if (refused is not null)
        {
            return refused;
        }

        var wasWaiting = night.IsWaiting(person);
        var result = night.Register(person, isOrganiser && actor != person && channel != Channel.Import ? Channel.Proxy : channel, clock.GetUtcNow(), isOrganiser);
        if (!result.IsSuccess)
        {
            return result.Refusal!;
        }

        nights.Outbox.Add(new RegistrationChanged(night.Id, person, true, actor, result.Value!.Channel) { OccurredAt = clock.GetUtcNow() });
        SayGotPlace(wasWaiting, night, person, actor, result.Value.Channel);
        await nights.SaveAsync(ct);
        return Result<RegistrationDto>.Ok(result.Value.ToDto());
    }

    /// <summary>
    /// Someone who was waiting is signed up by an organiser (nobody waiting can sign themself up): their place came from the
    /// waiting list, so it is said as every other place given from it is, and they are told they have one.
    /// </summary>
    private void SayGotPlace(bool wasWaiting, GameNight night, PersonId person, PersonId? actor, Channel channel)
    {
        if (wasWaiting)
        {
            nights.Outbox.Add(new WaitingListChanged(night.Id, person, WaitingListChange.Left, WaitingListReason.GotPlace, actor, channel) { OccurredAt = clock.GetUtcNow() });
        }
    }

    public Task<Result<bool>> WithdrawAsync(
        GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct, Func<CancellationToken, Task<Refusal?>>? refusal = null) =>
        nights.InTurnAsync(async () => refusal is not null && await refusal(ct) is { } notNow
            ? notNow
            : await WithdrawInTurnAsync(nightId, person, actor, channel, ct), ct);

    private async Task<Result<bool>> WithdrawInTurnAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        var (isOrganiser, refused) = await Permissions.CheckAsync(people, membership, person, actor, channel, ct);
        if (refused is not null)
        {
            return refused;
        }

        // Someone leaving the waiting list had no registration, so it is audited as a change to the waiting list instead.
        var wasRegistered = night.IsRegistered(person);
        var withdrawn = night.Withdraw(person, clock.GetUtcNow());
        if (withdrawn is not null)
        {
            return withdrawn;
        }

        var byAnOrganiser = isOrganiser && actor != person;
        var recorded = byAnOrganiser ? Channel.Proxy : channel;
        nights.Outbox.Add(wasRegistered
            ? new RegistrationChanged(night.Id, person, false, actor, recorded) { OccurredAt = clock.GetUtcNow() }
            : new WaitingListChanged(night.Id, person, WaitingListChange.Left, byAnOrganiser ? WaitingListReason.TakenOff : WaitingListReason.Stopped, actor, recorded) { OccurredAt = clock.GetUtcNow() });
        // The first person waiting moves up only while the host call or voting is open (FR-008); at any other time, people waiting stay on the list.
        if (phases is null || await phases.IsAnyPhaseOpenAsync(night.Id, ct))
        {
            GiveFreePlaces(night, nights.Outbox, clock.GetUtcNow());
        }

        await nights.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }

    public Task<Result<WaitingListEntryDto>> WaitForPlaceAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct) =>
        nights.InTurnAsync(() => WaitInTurnAsync(nightId, person, actor, channel, ct), ct);

    private async Task<Result<WaitingListEntryDto>> WaitInTurnAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        var (isOrganiser, refused) = await Permissions.CheckAsync(people, membership, person, actor, channel, ct);
        if (refused is not null)
        {
            return refused;
        }

        var joined = night.WaitForPlace(person, isOrganiser && actor != person && channel != Channel.Import ? Channel.Proxy : channel, clock.GetUtcNow());
        if (!joined.IsSuccess)
        {
            return joined.Refusal!;
        }

        nights.Outbox.Add(new WaitingListChanged(night.Id, person, WaitingListChange.Joined, null, actor, joined.Value!.Channel) { OccurredAt = clock.GetUtcNow() });
        await nights.SaveAsync(ct);
        return Result<WaitingListEntryDto>.Ok(new WaitingListEntryDto(person, joined.Value!.AskedAt));
    }

    /// <summary>
    /// The first people waiting get the places that are free, in the same unit of work as the change that freed them, so a free
    /// place and the person it goes to are never apart; each is now registered and gets the "You have a place" message.
    /// </summary>
    internal static void GiveFreePlaces(GameNight night, IOutbox outbox, DateTimeOffset now)
    {
        foreach (var promoted in night.GiveFreePlaces(now))
        {
            outbox.Add(new RegistrationChanged(night.Id, promoted, true, null, Channel.System) { OccurredAt = now });
            outbox.Add(new WaitingListChanged(night.Id, promoted, WaitingListChange.Left, WaitingListReason.GotPlace, null, Channel.System) { OccurredAt = now });
        }
    }
}

public sealed class GameNightQueries(IGameNightRepository nights, IMembershipQueries membership, TimeProvider clock) : IGameNightQueries
{
    public async Task<GameNightDto?> GetAsync(GameNightId id, CancellationToken ct) => await nights.GetManyAsync([id], ct) is [var night] ? night : null;

    public async Task<IReadOnlyDictionary<GameNightId, GameNightDto>> GetManyAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct) =>
        ids.Count == 0 ? new Dictionary<GameNightId, GameNightDto>() : (await nights.GetManyAsync(ids.ToHashSet(), ct)).ToDictionary(n => n.Id);

    public Task<string> GetClubPhaseScheduleAsync(CancellationToken ct) => ClubSchedule.TextAsync(nights, ct);

    public async Task<GameNightDto?> GetCurrentAsync(CancellationToken ct) => await nights.GetCurrentAsync(await TodayAsync(ct), ct);

    public async Task<GameNightDto?> GetUpcomingNightAsync(GameNightId id, CancellationToken ct) =>
        await nights.GetUpcomingNightAsync(id, await TodayAsync(ct), ct);

    public async Task<GameNightDto?> GetNextNightOfAsync(PersonId person, CancellationToken ct) =>
        await nights.GetNextNightOfAsync(person, await TodayAsync(ct), ct);

    public Task<IReadOnlyList<GameNightDto>> GetOpenAsync(CancellationToken ct) => nights.GetOpenAsync(ct);

    public async Task<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>> GetOpenOrRestorableAsync(CancellationToken ct) =>
        await nights.GetOpenOrRestorableAsync(await TodayAsync(ct), ct);

    public async Task<IReadOnlyList<GameNightDto>> GetUpcomingAsync(CancellationToken ct) => await nights.GetOpenAsync(await TodayAsync(ct), ct);

    public async Task<IReadOnlyList<GameNightDto>> GetPastAsync(CancellationToken ct) =>
        (await nights.GetBeforeAsync(await TodayAsync(ct), ct)).OrderByDescending(n => n.Date).ThenByDescending(n => n.StartTime).ToList();

    public async Task<(PageSlice<GameNightDto> Nights, IReadOnlyList<int>? Years)> FindPastAsync(
        int? year, bool cancelledOnly, int? page, int? pageSize, bool includeYears, CancellationToken ct) =>
        await nights.FindPastAsync(await TodayAsync(ct), year, cancelledOnly, page, pageSize, includeYears, ct);

    public async Task<(GameNightDto Night, DateOnly? Previous, DateOnly? Next)?> GetPastNightAsync(DateOnly date, CancellationToken ct) =>
        await nights.GetPastNightAsync(date, await TodayAsync(ct), ct);

    public async Task<GameNightDto?> GetLastNightAsync(CancellationToken ct) => await nights.GetLastNightAsync(await TodayAsync(ct), ct);

    public async Task<int> CountNightsAsync(CancellationToken ct) => await nights.CountNightsAsync(await TodayAsync(ct), ct);

    public Task<int> CountSeriesAsync(CancellationToken ct) => nights.CountSeriesAsync(ct);

    public Task<string?> GetSeriesNameAsync(Guid series, CancellationToken ct) => nights.GetSeriesNameAsync(series, ct);

    public async Task<IReadOnlyList<GameNightSeriesSummaryDto>> GetAllSeriesAsync(CancellationToken ct) =>
        (await nights.GetSeriesAsync(ct)).OrderBy(s => s.Ended).ThenBy(s => s.Name)
            .Select(s => new GameNightSeriesSummaryDto(s.Id, s.Name, s.Weekday, s.StartTime, s.ClosingTime, s.Venue, s.SkippedDates, s.Ended)).ToList();

    private async Task<DateOnly> TodayAsync(CancellationToken ct) => ClubClock.Today(await membership.GetClubSettingsAsync(ct), clock.GetUtcNow());

    public async Task<IReadOnlyList<RegistrationDto>> GetRegistrationsAsync(GameNightId id, CancellationToken ct) =>
        (await GetRegistrationsAsync([id], ct))[id];

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<RegistrationDto>>> GetRegistrationsAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct)
    {
        var found = await nights.GetRegistrationsAsync(ids, ct);
        return ids.Distinct().ToDictionary(id => id, id => (IReadOnlyList<RegistrationDto>)
            found.GetValueOrDefault(id, []).OrderBy(r => r.RegisteredAt).Select(r => r.ToDto()).ToList());
    }

    public Task<int> CountRegistrationsAsync(GameNightId id, CancellationToken ct) => nights.CountRegistrationsAsync(id, ct);

    public Task<bool> IsRegisteredAsync(GameNightId id, PersonId person, CancellationToken ct) => nights.IsRegisteredAsync(id, person, ct);

    public async Task<IReadOnlyDictionary<PersonId, DateTimeOffset>> GetWithdrawalsOnTheirWayAsync(GameNightId id, CancellationToken ct) =>
        (await GetWithdrawalsOnTheirWayAsync([id], ct))[id];

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyDictionary<PersonId, DateTimeOffset>>> GetWithdrawalsOnTheirWayAsync(
        IReadOnlyCollection<GameNightId> ids, CancellationToken ct)
    {
        var withdrawn = (await nights.GetUndeliveredRegistrationChangesAsync(ct)).Where(e => !e.Registered).ToLookup(e => e.GameNightId);
        return ids.Distinct().ToDictionary(id => id, id => (IReadOnlyDictionary<PersonId, DateTimeOffset>)
            withdrawn[id].GroupBy(e => e.PersonId).ToDictionary(g => g.Key, g => g.Max(e => e.OccurredAt)));
    }

    public async Task<IReadOnlyList<WaitingListEntryDto>> GetWaitingListAsync(GameNightId id, CancellationToken ct) =>
        (await GetWaitingListAsync([id], ct))[id];

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<WaitingListEntryDto>>> GetWaitingListAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct)
    {
        var found = await nights.GetWaitingListAsync(ids, ct);
        return ids.Distinct().ToDictionary(id => id, id => (IReadOnlyList<WaitingListEntryDto>)
            GameNight.InOrder(found.GetValueOrDefault(id, [])).Select(r => new WaitingListEntryDto(r.PersonId, r.AskedAt)).ToList());
    }

    public async Task<IReadOnlyDictionary<PersonId, int>> CountNightsRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct)
    {
        var counts = await nights.CountNightsRegisteredAsync(people, upTo, ct);
        return people.Distinct().ToDictionary(p => p, p => counts.GetValueOrDefault(p));
    }

    public Task<IReadOnlyDictionary<PersonId, DateOnly>> LastNightRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct) =>
        nights.LastNightRegisteredAsync(people, upTo, ct);
}

/// <summary>When an organiser merges a name-only member, repoint their registrations, past ones included.</summary>
/// <remarks>
/// A merge record keeps both people's registrations as they stood, the one that loses a clash included, so
/// nothing is lost and <see cref="UndoMergedRegistrations"/> can put them back (FR-006a). Two sign-ups that become one free
/// a place: while the host call or voting is open the first person waiting gets it, as whenever a place frees up (FR-008).
/// </remarks>
public sealed class RepointMergedRegistrations(IGameNightRepository nights, IMergeRecords<GameNight> records, TimeProvider clock, INightPhaseState phases) : IDomainEventHandler<PeopleMerged>
{
    public Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken) =>
        nights.InTurnAsync(() => MergeAsync(domainEvent, cancellationToken), cancellationToken);

    private async Task<bool> MergeAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        var kept = new List<NightRegistrations>();
        foreach (var night in await nights.GetWithPersonAsync(domainEvent.From, cancellationToken))
        {
            kept.Add(new NightRegistrations(night.Id.Value, night.SnapshotOf(domainEvent.From, domainEvent.To), night.WaitingListOf(domainEvent.From, domainEvent.To)));
            night.Repoint(domainEvent.From, domainEvent.To);
            if (night.WaitingList.Count > 0 && await phases.IsAnyPhaseOpenAsync(night.Id, cancellationToken))
            {
                RegisterUseCase.GiveFreePlaces(night, nights.Outbox, clock.GetUtcNow());
            }
        }

        records.Add(domainEvent.From, domainEvent.To, JsonSerializer.Serialize(kept, MergeJson.Options), clock.GetUtcNow());
        await nights.SaveAsync(cancellationToken);
        return true;
    }
}

/// <summary>
/// An organiser undid a claim: each night's sign-ups and waiting list entries go back as the merge record kept them, and a place
/// given since stays given (<see cref="GameNight.UndoMerge"/>). A place left free then goes to the first people waiting while the
/// host call or voting is open, as whenever one frees up (FR-008).
/// </summary>
public sealed class UndoMergedRegistrations(IGameNightRepository nights, IMergeRecords<GameNight> records, TimeProvider clock, INightPhaseState phases) : IDomainEventHandler<NameClaimUndone>
{
    public Task HandleAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken) =>
        nights.InTurnAsync(() => UndoAsync(domainEvent, cancellationToken), cancellationToken);

    private async Task<bool> UndoAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record)
        {
            return false;
        }

        foreach (var kept in JsonSerializer.Deserialize<List<NightRegistrations>>(record.Payload, MergeJson.Options) ?? [])
        {
            if (await nights.GetAsync(new GameNightId(kept.Night), cancellationToken) is { } night)
            {
                night.UndoMerge(domainEvent.NameOnly, domainEvent.Account, kept.Registrations, kept.WaitingList);
                if (night.WaitingList.Count > 0 && await phases.IsAnyPhaseOpenAsync(night.Id, cancellationToken))
                {
                    RegisterUseCase.GiveFreePlaces(night, nights.Outbox, clock.GetUtcNow());
                }
            }
        }

        record.UndoneAt = clock.GetUtcNow();
        await nights.SaveAsync(cancellationToken);
        return true;
    }
}

/// <summary>A night's registrations of the two merged people, as a merge record keeps them.</summary>
public sealed record NightRegistrations(Guid Night, IReadOnlyList<RegistrationSnapshot> Registrations, IReadOnlyList<WaitingListSnapshot>? WaitingList = null);

/// <summary>A club's past nights, written straight as closed nights with who came (the club import).</summary>
public sealed class RecordPastNights(IGameNightRepository nights, IMembershipQueries membership, TimeProvider clock) : IRecordPastNights
{
    public Task<IReadOnlyList<GameNightDto>> GetOnDateAsync(DateOnly date, CancellationToken ct) => nights.GetOnDateAsync(date, ct);

    public async Task<Result<GameNightDto>> RecordAsync(PastNight past, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can bring in the club's history.");
        }

        var now = clock.GetUtcNow();
        if (past.Date >= ClubClock.Today(await membership.GetClubSettingsAsync(ct), now))
        {
            return Refuse.Invalid("not-past", "Only nights before today are history.");
        }

        if ((await nights.GetOnDateAsync(past.Date, ct)).Count > 0)
        {
            return Refuse.Conflict("night-exists", $"There is already a game night on {past.Date:yyyy-MM-dd}.");
        }

        var night = GameNight.Schedule(past.Date, past.StartTime, past.ClosingTime, past.Venue, past.Tables, null, past.SeriesId, past.Name);
        foreach (var person in past.Attendees.Distinct())
        {
            night.Register(person, Channel.Import, now, byOrganiser: true);
        }

        night.Close();
        nights.Add(night);
        nights.Outbox.Add(new PastNightRecorded(night.Id, night.Date, night.Active.Count(), organiser) { OccurredAt = now });
        await nights.SaveAsync(ct);
        return Result<GameNightDto>.Ok(night.ToDto());
    }
}
