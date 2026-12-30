using System.Text.Json;
using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.GameNights.Data;

public sealed class GameNightsDbContext(DbContextOptions<GameNightsDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "gamenights";

    public DbSet<GameNight> GameNights => Set<GameNight>();
    public DbSet<GameNightSeries> Series => Set<GameNightSeries>();
    public DbSet<ClubPhaseSchedule> ClubSchedules => Set<ClubPhaseSchedule>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<GameNight>(e =>
        {
            e.ToTable(TableName("GameNight"));
            e.HasKey(n => n.Id);
            e.Property(n => n.Venue).HasMaxLength(400);
            e.Property(n => n.Status).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(n => n.Date);
            e.Ignore(n => n.Active);
            e.OwnsMany(n => n.Registrations, r =>
            {
                r.ToTable(TableName("Registration"));
                r.WithOwner().HasForeignKey("GameNightId");
                r.Property<int>("Id");
                r.HasKey("Id");
                r.Property(x => x.Channel).HasConversion<string>().HasMaxLength(16);
            });
            e.Navigation(n => n.Registrations).HasField("_registrations");
            // The waiting list (#113): WaitingListEntry(NightId, PersonId, AskedAt), owned by the night.
            e.Ignore(n => n.IsFull);
            e.Ignore(n => n.WaitingInOrder);
            e.OwnsMany(n => n.WaitingList, r =>
            {
                r.ToTable(TableName("WaitingListEntry"));
                r.WithOwner().HasForeignKey("NightId");
                r.Property<int>("Id");
                r.HasKey("Id");
                // One place each on a night's list, whatever arrives together.
                r.HasIndex("NightId", nameof(WaitingListEntry.PersonId)).IsUnique();
                r.Property(x => x.Channel).HasConversion<string>().HasMaxLength(16);
            });
            e.Navigation(n => n.WaitingList).HasField("_waitingList");
            e.Property(n => n.Name).HasMaxLength(200);
            e.Property(n => n.SelectionMode).HasMaxLength(64);
            e.Property(n => n.TableBuilding).HasMaxLength(64);
            e.HasIndex(n => n.SeriesId);
        });
        modelBuilder.Entity<GameNightSeries>(e =>
        {
            e.ToTable(TableName("Series"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Name).HasMaxLength(200);
            e.Property(s => s.Venue).HasMaxLength(400);
            e.Property(s => s.Skipped).HasMaxLength(4000);
            e.Property(s => s.SkipReasons).HasMaxLength(8000);
            e.Property(s => s.PhaseSchedule).HasMaxLength(400);
            e.Property(s => s.SelectionMode).HasMaxLength(64);
            e.Property(s => s.TableBuilding).HasMaxLength(64);
            e.Property(s => s.Weekday).HasConversion<string>().HasMaxLength(16);
            e.Ignore(s => s.SkippedDates);
            e.Ignore(s => s.SkipReasonsByDate);
            e.Ignore(s => s.RRule);
        });
        modelBuilder.Entity<ClubPhaseSchedule>(e =>
        {
            e.ToTable(TableName("ClubPhaseSchedule"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Schedule).HasMaxLength(4000);
        });
        MapMergeRecords(modelBuilder);
    }
}

public sealed class GameNightRepository(GameNightsDbContext db, RequestReads? reads = null) : IGameNightRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public IOutbox Outbox => db;

    // By name without the version: an event saved before an upgrade is still on its way after it.
    private static readonly string RegistrationChangedName = typeof(RegistrationChanged).FullName + ",";

    public Task<IReadOnlyList<RegistrationChanged>> GetUndeliveredRegistrationChangesAsync(CancellationToken ct) =>
        _reads.OnceAsync<IReadOnlyList<RegistrationChanged>>(this, null, async () =>
            (await db.Outbox.AsNoTracking().Where(m => m.DispatchedAt == null && m.Type.StartsWith(RegistrationChangedName)).OrderBy(m => m.Id).Select(m => m.Payload).ToListAsync(ct))
                .Select(p => JsonSerializer.Deserialize<RegistrationChanged>(p, OutboxDbContextBase.JsonOptions)!).ToList());

    public Task<GameNight?> GetAsync(GameNightId id, CancellationToken ct) =>
        _reads.OnceAsync(this, id, () => db.GameNights.FirstOrDefaultAsync(n => n.Id == id, ct));

    /// <summary>The open nights from the date on, soonest first; with a person, the nights they are coming to before the others.</summary>
    private IQueryable<GameNight> Open(DateOnly from, PersonId? comingFirst = null)
    {
        var open = db.GameNights.Where(n => n.Status == GameNightStatus.Open && n.Date >= from);
        var byDate = comingFirst is { } person
            ? open.OrderByDescending(n => n.Registrations.Any(r => !r.Withdrawn && r.PersonId == person)).ThenBy(n => n.Date)
            : open.OrderBy(n => n.Date);
        return byDate.ThenBy(n => n.StartTime).ThenBy(n => n.Id);
    }

    public Task<GameNightDto?> GetCurrentAsync(DateOnly today, CancellationToken ct) =>
        _reads.OnceAsync(this, today, () => Open(today).Select(GameNightMap.Details).FirstOrDefaultAsync(ct));

    public Task<GameNightDto?> GetUpcomingNightAsync(GameNightId id, DateOnly today, CancellationToken ct) =>
        _reads.OnceAsync(this, (id, today), () => Open(today).Where(n => n.Id == id).Select(GameNightMap.Details).FirstOrDefaultAsync(ct));

    public async Task<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>> GetOpenOrRestorableAsync(DateOnly today, CancellationToken ct) =>
        (await db.GameNights.Where(n => n.Status == GameNightStatus.Open || (n.Status == GameNightStatus.Cancelled && n.Date >= today))
            .OrderBy(n => n.Date).ThenBy(n => n.StartTime)
            .Select(n => new { n.Id, n.SelectionMode, n.TableBuilding }).ToListAsync(ct))
            .Select(n => (n.Id, n.SelectionMode, n.TableBuilding)).ToList();

    public Task<GameNightDto?> GetNextNightOfAsync(PersonId person, DateOnly today, CancellationToken ct) =>
        Open(today, comingFirst: person).Select(GameNightMap.Details).FirstOrDefaultAsync(ct);

    public Task<IReadOnlyList<GameNightDto>> GetOpenAsync(CancellationToken ct) => GetOpenAsync(DateOnly.MinValue, ct);

    public Task<IReadOnlyList<GameNightDto>> GetOpenAsync(DateOnly from, CancellationToken ct) =>
        _reads.OnceAsync<IReadOnlyList<GameNightDto>>(this, from, async () => await Open(from).Select(GameNightMap.Details).ToListAsync(ct));

    public async Task<IReadOnlyList<GameNightDto>> GetBeforeAsync(DateOnly day, CancellationToken ct) =>
        await db.GameNights.Where(n => n.Date < day).Select(GameNightMap.Details).ToListAsync(ct);

    public Task<IReadOnlyList<GameNightDto>> GetManyAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct) =>
        _reads.RowsAsync(this, ids, missing => db.GameNights.Where(n => EF.Parameter(missing.ToList()).Contains(n.Id)).Select(GameNightMap.Details).ToListAsync(ct), n => n.Id);

    public async Task<(PageSlice<GameNightDto> Nights, IReadOnlyList<int>? Years)> FindPastAsync(
        DateOnly before, int? year, bool cancelledOnly, int? page, int? pageSize, bool includeYears, CancellationToken ct)
    {
        var past = db.GameNights.AsNoTracking().Where(n => n.Date < before);
        var years = includeYears ? await past.Select(n => n.Date.Year).Distinct().OrderByDescending(y => y).ToListAsync(ct) : null;
        if (year is { } y)
        {
            // By date and not by the year of it, so the index on the date is used.
            var (from, to) = (new DateOnly(Math.Clamp(y, 1, 9999), 1, 1), new DateOnly(Math.Clamp(y, 1, 9999), 12, 31));
            past = y is < 1 or > 9999 ? past.Where(n => false) : past.Where(n => n.Date >= from && n.Date <= to);
        }

        if (cancelledOnly)
        {
            past = past.Where(n => n.Status == GameNightStatus.Cancelled);
        }

        var ordered = past.OrderByDescending(n => n.Date).ThenByDescending(n => n.StartTime).ThenBy(n => n.Id).Select(GameNightMap.Details);
        if (page is null && pageSize is null)
        {
            var all = await ordered.ToListAsync(ct);
            return (new PageSlice<GameNightDto>(all, all.Count, 1, all.Count), years);
        }

        var size = pageSize ?? Paging.DefaultPageSize;
        var total = await past.CountAsync(ct);
        var at = Paging.Clamp(page ?? 1, total, size);
        return (new PageSlice<GameNightDto>(await ordered.Skip((at - 1) * size).Take(size).ToListAsync(ct), total, at, size), years);
    }

    /// <summary>The nights held: not cancelled, dated before the day.</summary>
    private IQueryable<GameNight> Held(DateOnly before) =>
        db.GameNights.AsNoTracking().Where(n => n.Date < before && n.Status != GameNightStatus.Cancelled);

    public async Task<(GameNightDto Night, DateOnly? Previous, DateOnly? Next)?> GetPastNightAsync(DateOnly date, DateOnly before, CancellationToken ct)
    {
        if (await Held(before).Where(n => n.Date == date).OrderByDescending(n => n.StartTime).ThenBy(n => n.Id).Select(GameNightMap.Details).FirstOrDefaultAsync(ct) is not { } night)
        {
            return null;
        }

        var previous = await Held(date).MaxAsync(n => (DateOnly?)n.Date, ct);
        return (night, previous, await Held(before).Where(n => n.Date > date).MinAsync(n => (DateOnly?)n.Date, ct));
    }

    public Task<GameNightDto?> GetLastNightAsync(DateOnly before, CancellationToken ct) =>
        Held(before).OrderByDescending(n => n.Date).ThenByDescending(n => n.StartTime).ThenBy(n => n.Id).Select(GameNightMap.Details).FirstOrDefaultAsync(ct);

    public Task<int> CountNightsAsync(DateOnly today, CancellationToken ct) =>
        db.GameNights.CountAsync(n => n.Date < today ? n.Status != GameNightStatus.Cancelled : n.Status == GameNightStatus.Open && !db.Series.Any(s => s.Id == n.SeriesId && !s.Ended), ct);

    public Task<int> CountSeriesAsync(CancellationToken ct) => db.Series.CountAsync(s => !s.Ended, ct);

    public Task<string?> GetSeriesNameAsync(Guid series, CancellationToken ct) =>
        db.Series.Where(s => s.Id == series).Select(s => (string?)s.Name).FirstOrDefaultAsync(ct);

    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Registration>>> GetRegistrationsAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct) =>
        _reads.ForEachAsync<GameNightId, IReadOnlyList<Registration>>(this, ids, async missing =>
            (await db.GameNights.AsNoTracking().Where(n => EF.Parameter(missing.ToList()).Contains(n.Id))
                .SelectMany(n => n.Registrations.Where(r => !r.Withdrawn), (n, r) => new { n.Id, Registration = r, Row = EF.Property<int>(r, "Id") })
                .OrderBy(r => r.Row).ToListAsync(ct))
            .GroupBy(r => r.Id).ToDictionary(g => g.Key, g => (IReadOnlyList<Registration>)g.Select(r => r.Registration).ToList()));

    public Task<int> CountRegistrationsAsync(GameNightId id, CancellationToken ct) =>
        db.GameNights.Where(n => n.Id == id).SelectMany(n => n.Registrations).CountAsync(r => !r.Withdrawn, ct);

    public Task<bool> IsRegisteredAsync(GameNightId id, PersonId person, CancellationToken ct) =>
        _reads.OnceAsync(this, (id, person), () => db.GameNights.AnyAsync(n => n.Id == id && n.Registrations.Any(r => !r.Withdrawn && r.PersonId == person), ct));

    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<WaitingListEntry>>> GetWaitingListAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct) =>
        _reads.ForEachAsync<GameNightId, IReadOnlyList<WaitingListEntry>>(this, ids, async missing =>
            (await db.GameNights.AsNoTracking().Where(n => EF.Parameter(missing.ToList()).Contains(n.Id))
                .SelectMany(n => n.WaitingList, (n, r) => new { n.Id, Entry = r, Row = EF.Property<int>(r, "Id") })
                .OrderBy(r => r.Row).ToListAsync(ct))
            .GroupBy(r => r.Id).ToDictionary(g => g.Key, g => (IReadOnlyList<WaitingListEntry>)g.Select(r => r.Entry).ToList()));

    /// <summary>The nights, not cancelled, up to and including the date, each with the people among these coming to it.</summary>
    private IQueryable<PersonNight> NightsOf(IReadOnlyCollection<PersonId> people, DateOnly upTo) =>
        db.GameNights.Where(n => n.Date <= upTo && n.Status != GameNightStatus.Cancelled)
            .SelectMany(n => n.Registrations.Where(r => !r.Withdrawn && EF.Parameter(people.ToList()).Contains(r.PersonId)),
                (n, r) => new PersonNight { Person = r.PersonId, Night = n.Id, Date = n.Date });

    private sealed class PersonNight
    {
        public PersonId Person { get; init; }
        public GameNightId Night { get; init; }
        public DateOnly Date { get; init; }
    }

    public async Task<IReadOnlyDictionary<PersonId, int>> CountNightsRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct) =>
        await NightsOf(people, upTo).GroupBy(n => n.Person).Select(g => new { g.Key, Count = g.Select(n => n.Night).Distinct().Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);

    public async Task<IReadOnlyDictionary<PersonId, DateOnly>> LastNightRegisteredAsync(IReadOnlyCollection<PersonId> people, DateOnly upTo, CancellationToken ct) =>
        await NightsOf(people, upTo).GroupBy(n => n.Person).Select(g => new { g.Key, Last = g.Max(n => n.Date) })
            .ToDictionaryAsync(g => g.Key, g => g.Last, ct);

    public async Task<IReadOnlyDictionary<Guid, DateOnly>> GetNextOpenNightDatesAsync(DateOnly from, CancellationToken ct) =>
        await db.GameNights.Where(n => n.SeriesId != null && n.Status == GameNightStatus.Open && n.Date >= from)
            .GroupBy(n => n.SeriesId!.Value).Select(g => new { g.Key, Next = g.Min(n => n.Date) })
            .ToDictionaryAsync(g => g.Key, g => g.Next, ct);

    public async Task<IReadOnlyList<GameNight>> GetWithPersonAsync(PersonId person, CancellationToken ct) =>
        await db.GameNights.Where(n => n.Registrations.Any(r => r.PersonId == person) || n.WaitingList.Any(r => r.PersonId == person)).ToListAsync(ct);

    public void Add(GameNight night) => db.GameNights.Add(night);

    public async Task<IReadOnlyList<GameNightDto>> GetOnDateAsync(DateOnly date, CancellationToken ct) =>
        await db.GameNights.Where(n => n.Date == date).Select(GameNightMap.Details).ToListAsync(ct);

    public async Task<IReadOnlyList<GameNight>> GetOfSeriesAsync(Guid seriesId, CancellationToken ct) =>
        await db.GameNights.Where(n => n.SeriesId == seriesId).ToListAsync(ct);

    public Task<IReadOnlyList<GameNightSeries>> GetSeriesAsync(CancellationToken ct) =>
        _reads.OnceAsync<IReadOnlyList<GameNightSeries>>(this, null, async () => await db.Series.ToListAsync(ct));

    public Task<GameNightSeries?> GetSeriesAsync(Guid id, CancellationToken ct) => db.Series.FirstOrDefaultAsync(s => s.Id == id, ct);

    public void AddSeries(GameNightSeries series) => db.Series.Add(series);

    public async Task<ClubPhaseSchedule?> GetClubPhaseScheduleAsync(CancellationToken ct) =>
        db.HeldRow<ClubPhaseSchedule>() ?? await db.ClubSchedules.FirstOrDefaultAsync(ct);

    public void AddClubPhaseSchedule(ClubPhaseSchedule schedule) => db.ClubSchedules.Add(schedule);

    public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => db.InTurnAsync(change, ct);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public static class GameNightsModule
{
    public static IServiceCollection AddGameNightsModule(this IServiceCollection services)
    {
        services.AddScoped<IGameNightRepository, GameNightRepository>();
        services.AddScoped<IGameNightQueries, GameNightQueries>();
        // #117: the club's phase schedule is GameNights', copied from Membership first.
        services.AddScoped<ISetClubPhaseSchedule, SetClubPhaseSchedule>();
        services.AddScoped<GameKnights.SharedKernel.Application.IUpgradeStep, CopyClubPhaseSchedule>();
        services.AddScoped<IScheduleGameNight, ScheduleGameNightUseCase>();
        services.AddScoped<IScheduleNights, ScheduleNights>();
        services.AddScoped<IOpenNextNights, OpenNextNights>();
        services.AddScoped<RegisterUseCase>();
        services.AddScoped<IRegister>(sp => sp.GetRequiredService<RegisterUseCase>());
        services.AddScoped<INightPlaces, NightPlaces>();
        services.AddScoped<ISignUpHost>(sp => sp.GetRequiredService<RegisterUseCase>());
        services.AddScoped<IRecordPastNights, RecordPastNights>();
        services.AddScoped<IMergeRecords<GameNight>>(sp => new MergeRecords<GameNight>(sp.GetRequiredService<GameNightsDbContext>()));
        services.AddScoped<IDomainEventHandler<PeopleMerged>, RepointMergedRegistrations>();
        services.AddScoped<IDomainEventHandler<NameClaimUndone>, UndoMergedRegistrations>();
        // #120: Selection raises HostNominated; GameNights signs the host up through its own use case and inbox.
        services.AddScoped<IDomainEventHandler<GameKnights.Selection.Contracts.HostNominated>, SignUpNominatedHost>();
        // #113: Selection says when a phase opens; GameNights gives the free places to the people waiting.
        services.AddScoped<IDomainEventHandler<GameKnights.Selection.Contracts.PhaseOpenedOrReopened>, GivePlacesWhenAPhaseOpens>();
        return services;
    }
}
