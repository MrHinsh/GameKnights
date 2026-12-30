using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Fakes;

/// <summary>Collects events a use case adds to its outbox.</summary>
public sealed class ListOutbox : IOutbox
{
    public List<IDomainEvent> Events { get; } = [];

    public void Add(IDomainEvent domainEvent) => Events.Add(domainEvent);
}

/// <summary>A fake's answer for many nights, from its answer for one.</summary>
public static class EachNight
{
    public static async Task<IReadOnlyDictionary<GameNightId, T>> Of<T>(IEnumerable<GameNightId> nights, Func<GameNightId, Task<T>> read)
    {
        var answers = new Dictionary<GameNightId, T>();
        foreach (var night in nights.Distinct())
        {
            answers[night] = await read(night);
        }

        return answers;
    }
}

public sealed class InMemoryPeople : IPeopleRepository, IPeopleQueries
{
    public List<Person> All { get; } = [];
    public ListOutbox Events { get; } = new();
    public IOutbox Outbox => Events;

    public Task<Person?> GetAsync(PersonId id, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(p => p.Id == id));
    public Task<Person?> FindByNormalizedNameAsync(string normalizedName, CancellationToken ct) =>
        Task.FromResult(All.FirstOrDefault(p => p.NormalizedName == normalizedName));
    public Task<Person?> FindByIdentityAsync(string provider, string subject, CancellationToken ct) =>
        Task.FromResult(All.FirstOrDefault(p => p.Identities.Any(i => i.Provider == provider && i.Subject == subject)));
    public Task<Person?> FindByEmailAsync(string email, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(p => p.Email == email));
    public Task<IReadOnlyList<Person>> GetManyAsync(IReadOnlyCollection<PersonId> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Person>>(All.Where(p => ids.Contains(p.Id)).ToList());
    public Task<IReadOnlyList<Person>> GetNameOnlyAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Person>>(All.Where(p => p.Kind == PersonKind.NameOnly).ToList());
    public Task<IReadOnlyList<Person>> GetAccountsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Person>>(All.Where(p => p.Kind == PersonKind.Account).ToList());
    public Task<int> CountPeopleAsync(CancellationToken ct) => Task.FromResult(All.Count(p => p.Kind == PersonKind.Account || p.MergedInto is null));
    public void Add(Person person) => All.Add(person);
    public List<TestAccountLink> TestLinks { get; } = [];
    public Task<TestAccountLink?> GetTestLinkAsync(PersonId person, CancellationToken ct) => Task.FromResult(TestLinks.FirstOrDefault(l => l.PersonId == person));
    public Task<TestAccountLink?> FindWaitingTestLinkAsync(string email, CancellationToken ct) =>
        Task.FromResult(TestLinks.FirstOrDefault(l => l.Email == email && l.Subject == null));
    public void AddTestLink(TestAccountLink link) => TestLinks.Add(link);
    public Task<bool> HasMergedIntoAsync(PersonId account, CancellationToken ct) => Task.FromResult(All.Any(p => p.MergedInto == account));
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<bool> SaveNameAsync(CancellationToken ct) => Task.FromResult(true);

    Task<IReadOnlyList<PersonSummary>> IPeopleQueries.GetAccountsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PersonSummary>>(All.Where(p => p.Kind == PersonKind.Account).Select(Summary).ToList());

    Task<PersonSummary?> IPeopleQueries.GetAsync(PersonId id, CancellationToken ct) =>
        Task.FromResult(All.FirstOrDefault(p => p.Id == id) is { } found
            ? Summary(found.MergedInto is { } into ? All.First(p => p.Id == into) : found) // as PeopleQueries: a merged name is its account
            : null);
    public Task<IReadOnlyDictionary<PersonId, PersonSummary>> GetManyAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<PersonId, PersonSummary>>(All.Where(p => ids.Contains(p.Id)).ToDictionary(p => p.Id, Summary));
    public Task<IReadOnlyList<PersonSummary>> GetNameOnlyMembersAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PersonSummary>>(All.Where(p => p.Kind == PersonKind.NameOnly).Select(Summary).ToList());
    public Task<string?> GetEmailAsync(PersonId id, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(p => p.Id == id)?.Email);
    public Task<string?> GetNotificationsEmailAsync(PersonId id, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(p => p.Id == id)?.NotificationsEmail);
    public Task<IReadOnlyDictionary<PersonId, string>> GetEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<PersonId, string>>(All.Where(p => ids.Contains(p.Id) && p.Email is not null).ToDictionary(p => p.Id, p => p.Email!));
    public Task<IReadOnlyDictionary<PersonId, string>> GetNotificationsEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<PersonId, string>>(All.Where(p => ids.Contains(p.Id) && p.NotificationsEmail is not null).ToDictionary(p => p.Id, p => p.NotificationsEmail!));

    public async Task<PersonSummary?> GetBySignInAsync(string provider, string subject, CancellationToken ct) =>
        await FindByIdentityAsync(provider, subject, ct) is { } p ? Summary(p) : null;
    public Task<IReadOnlyList<MergedName>> GetMergedNamesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<MergedName>>(All.Where(p => p.MergedInto is not null).Select(p => new MergedName(p.DisplayName, p.MergedInto!.Value)).ToList());

    private static PersonSummary Summary(Person p) =>
        new(p.Id, p.DisplayName, p.Kind == PersonKind.Account ? PersonKindDto.Account : PersonKindDto.NameOnly);
}

public sealed class InMemoryGameNights : IGameNightRepository
{
    public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => change();

    public List<GameNight> All { get; } = [];
    public ListOutbox Events { get; } = new();
    public IOutbox Outbox => Events;
    /// <summary>Nothing delivers events here, so none is on its way.</summary>
    public Task<IReadOnlyList<RegistrationChanged>> GetUndeliveredRegistrationChangesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RegistrationChanged>>([]);

    /// <summary>How many times one night was read by its id.</summary>
    public int NightReads { get; private set; }
    public Task<GameNight?> GetAsync(GameNightId id, CancellationToken ct)
    {
        NightReads++;
        return Task.FromResult(All.FirstOrDefault(n => n.Id == id));
    }
    private static List<GameNightDto> Details(IEnumerable<GameNight> nights) => nights.Select(n => n.ToDto()).ToList();
    private IEnumerable<GameNight> Open(DateOnly from) =>
        All.Where(n => n.Status == GameNightStatus.Open && n.Date >= from).OrderBy(n => n.Date).ThenBy(n => n.StartTime);
    public Task<GameNightDto?> GetCurrentAsync(DateOnly today, CancellationToken ct) => Task.FromResult(Open(today).FirstOrDefault()?.ToDto());
    public Task<GameNightDto?> GetUpcomingNightAsync(GameNightId id, DateOnly today, CancellationToken ct) =>
        Task.FromResult(Open(today).FirstOrDefault(n => n.Id == id)?.ToDto());
    public Task<GameNightDto?> GetNextNightOfAsync(PersonId person, DateOnly today, CancellationToken ct) =>
        Task.FromResult((Open(today).FirstOrDefault(n => n.Active.Any(r => r.PersonId == person)) ?? Open(today).FirstOrDefault())?.ToDto());
    public Task<IReadOnlyList<GameNightDto>> GetOpenAsync(CancellationToken ct) => GetOpenAsync(DateOnly.MinValue, ct);
    public Task<IReadOnlyList<GameNightDto>> GetOpenAsync(DateOnly from, CancellationToken ct) => Task.FromResult<IReadOnlyList<GameNightDto>>(Details(Open(from)));
    /// <summary>How many times the nights a default change must fix were read.</summary>
    public int OpenOrRestorableReads { get; private set; }
    public Task<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>> GetOpenOrRestorableAsync(DateOnly today, CancellationToken ct)
    {
        OpenOrRestorableReads++;
        return Task.FromResult<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>>(
            All.Where(n => n.Status == GameNightStatus.Open || (n.Status == GameNightStatus.Cancelled && n.Date >= today))
                .OrderBy(n => n.Date).ThenBy(n => n.StartTime).Select(n => (n.Id, n.SelectionMode, n.TableBuilding)).ToList());
    }
    public Task<IReadOnlyList<GameNight>> GetWithPersonAsync(PersonId person, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GameNight>>(All.Where(n => n.Registrations.Any(r => r.PersonId == person) || n.WaitingList.Any(r => r.PersonId == person)).ToList());
    public Task<IReadOnlyList<GameNightDto>> GetBeforeAsync(DateOnly day, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GameNightDto>>(Details(All.Where(n => n.Date < day)));
    public Task<IReadOnlyList<GameNightDto>> GetManyAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct)
    {
        NightReads++;
        return Task.FromResult<IReadOnlyList<GameNightDto>>(Details(All.Where(n => ids.Contains(n.Id))));
    }
    private IEnumerable<GameNight> Held(DateOnly before) =>
        All.Where(n => n.Date < before && n.Status != GameNightStatus.Cancelled).OrderByDescending(n => n.Date).ThenByDescending(n => n.StartTime);
    public Task<(PageSlice<GameNightDto> Nights, IReadOnlyList<int>? Years)> FindPastAsync(
        DateOnly before, int? year, bool cancelledOnly, int? page, int? pageSize, bool includeYears, CancellationToken ct)
    {
        var past = All.Where(n => n.Date < before).ToList();
        var found = Details(past.Where(n => (year is null || n.Date.Year == year) && (!cancelledOnly || n.Status == GameNightStatus.Cancelled))
            .OrderByDescending(n => n.Date).ThenByDescending(n => n.StartTime));
        IReadOnlyList<int>? years = includeYears ? past.Select(n => n.Date.Year).Distinct().OrderDescending().ToList() : null;
        return Task.FromResult((Paging.Page(found, page, pageSize).Value!, years));
    }
    public Task<(GameNightDto Night, DateOnly? Previous, DateOnly? Next)?> GetPastNightAsync(DateOnly date, DateOnly before, CancellationToken ct)
    {
        var held = Held(before).ToList();
        return Task.FromResult<(GameNightDto Night, DateOnly? Previous, DateOnly? Next)?>(held.FirstOrDefault(n => n.Date == date) is { } night
            ? (night.ToDto(), held.Where(n => n.Date < date).Max(n => (DateOnly?)n.Date), held.Where(n => n.Date > date).Min(n => (DateOnly?)n.Date))
            : null);
    }
    public Task<GameNightDto?> GetLastNightAsync(DateOnly before, CancellationToken ct) => Task.FromResult(Held(before).FirstOrDefault()?.ToDto());
    public Task<int> CountNightsAsync(DateOnly today, CancellationToken ct) =>
        Task.FromResult(Held(today).Count() + All.Count(n => n.Date >= today && n.Status == GameNightStatus.Open && !Series.Any(s => s.Id == n.SeriesId && !s.Ended)));
    public Task<int> CountSeriesAsync(CancellationToken ct) => Task.FromResult(Series.Count(s => !s.Ended));
    public Task<string?> GetSeriesNameAsync(Guid series, CancellationToken ct) => Task.FromResult(Series.FirstOrDefault(s => s.Id == series)?.Name);
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Registration>>> GetRegistrationsAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<GameNightId, IReadOnlyList<Registration>>>(
            All.Where(n => ids.Contains(n.Id)).ToDictionary(n => n.Id, n => (IReadOnlyList<Registration>)n.Active.ToList()));
    public Task<int> CountRegistrationsAsync(GameNightId id, CancellationToken ct) =>
        Task.FromResult(All.Where(n => n.Id == id).Sum(n => n.Active.Count()));
    public Task<bool> IsRegisteredAsync(GameNightId id, PersonId person, CancellationToken ct) =>
        Task.FromResult(All.Any(n => n.Id == id && n.Active.Any(r => r.PersonId == person)));
    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<WaitingListEntry>>> GetWaitingListAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<GameNightId, IReadOnlyList<WaitingListEntry>>>(
            All.Where(n => ids.Contains(n.Id)).ToDictionary(n => n.Id, n => (IReadOnlyList<WaitingListEntry>)n.WaitingList.ToList()));
    private ILookup<PersonId, GameNight> NightsOf(IReadOnlyCollection<PersonId> people, DateOnly upTo) =>
        All.Where(n => n.Date <= upTo && n.Status != GameNightStatus.Cancelled)
            .SelectMany(n => n.Active.Select(r => r.PersonId).Where(people.Contains).Distinct().Select(p => (Person: p, Night: n)))
            .ToLookup(x => x.Person, x => x.Night);
    public Task<IReadOnlyDictionary<PersonId, int>> CountNightsRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<PersonId, int>>(NightsOf(people, upTo).ToDictionary(g => g.Key, g => g.Count()));
    public Task<IReadOnlyDictionary<PersonId, DateOnly>> LastNightRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<PersonId, DateOnly>>(NightsOf(people, upTo).ToDictionary(g => g.Key, g => g.Max(n => n.Date)));
    public Task<IReadOnlyDictionary<Guid, DateOnly>> GetNextOpenNightDatesAsync(DateOnly from, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, DateOnly>>(All.Where(n => n.SeriesId is not null && n.Status == GameNightStatus.Open && n.Date >= from)
            .GroupBy(n => n.SeriesId!.Value).ToDictionary(g => g.Key, g => g.Min(n => n.Date)));
    public void Add(GameNight night) => All.Add(night);
    public Task<IReadOnlyList<GameNightDto>> GetOnDateAsync(DateOnly date, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GameNightDto>>(Details(All.Where(n => n.Date == date)));
    public List<GameNightSeries> Series { get; } = [];
    public Task<IReadOnlyList<GameNight>> GetOfSeriesAsync(Guid seriesId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<GameNight>>(All.Where(n => n.SeriesId == seriesId).ToList());
    public Task<IReadOnlyList<GameNightSeries>> GetSeriesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<GameNightSeries>>(Series.ToList());
    public Task<GameNightSeries?> GetSeriesAsync(Guid id, CancellationToken ct) => Task.FromResult(Series.FirstOrDefault(s => s.Id == id));
    public void AddSeries(GameNightSeries series) => Series.Add(series);
    /// <summary>The club's phase schedule (#117); null until a test or the use case sets one.</summary>
    public ClubPhaseSchedule? ClubSchedule { get; set; }
    public Task<ClubPhaseSchedule?> GetClubPhaseScheduleAsync(CancellationToken ct) => Task.FromResult(ClubSchedule);
    public void AddClubPhaseSchedule(ClubPhaseSchedule schedule) => ClubSchedule = schedule;
    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Roles only; tests that need club settings set them.</summary>
public sealed class FakeMembership : IMembershipQueries, IMarkNewcomers
{
    public Dictionary<PersonId, RoleDto> Roles { get; } = [];
    /// <summary>Newcomer marks: true marked new, false marked not new (FR-022b).</summary>
    public Dictionary<PersonId, bool> Marks { get; } = [];
    public List<NewcomerMarkChanged> MarkEvents { get; } = [];

    /// <summary>How many times the marks have been read, so a test can say who needs them.</summary>
    public int MarkReads { get; private set; }

    public Task<IReadOnlyDictionary<PersonId, bool>> GetNewcomerMarksAsync(CancellationToken ct)
    {
        MarkReads++;
        return Task.FromResult<IReadOnlyDictionary<PersonId, bool>>(new Dictionary<PersonId, bool>(Marks));
    }

    public Task<Result<IReadOnlyList<PersonId>>> SetAsync(PersonId person, bool isNew, PersonId organiser, CancellationToken ct)
    {
        if (!Roles.TryGetValue(organiser, out var r) || r != RoleDto.Organiser)
        {
            return Task.FromResult<Result<IReadOnlyList<PersonId>>>(Refuse.Forbidden("organisers-only", "Only organisers can mark someone as new."));
        }

        if (!Marks.TryGetValue(person, out var was) || was != isNew)
        {
            Marks[person] = isNew;
            MarkEvents.Add(new NewcomerMarkChanged(person, isNew, organiser));
        }

        return Task.FromResult(Result<IReadOnlyList<PersonId>>.Ok(Marks.Where(m => m.Value).Select(m => m.Key).ToList()));
    }
    public ClubSettingsDto? Settings { get; set; }

    public int ClubSettingsReads { get; private set; }

    public Task<ClubSettingsDto> GetClubSettingsAsync(CancellationToken ct)
    {
        ClubSettingsReads++;
        return Task.FromResult(Settings ?? throw new InvalidOperationException("Set FakeMembership.Settings first."));
    }

    public Task<RoleDto?> GetRoleAsync(PersonId person, CancellationToken ct) =>
        Task.FromResult<RoleDto?>(Roles.TryGetValue(person, out var r) ? r : null);
    public Task<IReadOnlyList<PersonId>> GetOrganisersAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PersonId>>(Roles.Where(r => r.Value == RoleDto.Organiser).Select(r => r.Key).ToList());
    public HashSet<PersonId> SystemAdmins { get; } = [];
    public Task<int> CountSystemAdminsAsync(CancellationToken ct) => Task.FromResult(SystemAdmins.Count);
    public Task<bool> IsSystemAdminAsync(PersonId person, CancellationToken ct) => Task.FromResult(SystemAdmins.Contains(person));
    public Task<IReadOnlyDictionary<PersonId, (RoleDto Role, bool IsSystemAdmin)>> GetRolesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<PersonId, (RoleDto Role, bool IsSystemAdmin)>>(
            Roles.Where(r => people.Contains(r.Key)).ToDictionary(r => r.Key, r => (r.Value, SystemAdmins.Contains(r.Key))));
    public Task<IReadOnlyList<AuditEntryDto>> GetAuditTrailAsync(int take, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<AuditEntryDto>>([]);
    public Task<AuditPageDto> FindAuditAsync(AuditFilter filter, CancellationToken ct) =>
        Task.FromResult(new AuditPageDto([], 0, []));
    public Task<IReadOnlyCollection<string>> FindAuditIdsAsync(AuditFilter filter, CancellationToken ct) => Task.FromResult<IReadOnlyCollection<string>>([]);
}

/// <summary>Unsigned club links for tests: "club:version".</summary>
public sealed class PlainClubLinks : IClubLinks
{
    public string Create(int version) => $"club:{version}";

    public int? Read(string token) =>
        token.StartsWith("club:", StringComparison.Ordinal) && int.TryParse(token.AsSpan(5), out var v) ? v : null;
}
