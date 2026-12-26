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

public sealed class GameNightRepository(GameNightsDbContext db) : IGameNightRepository
{
    public IOutbox Outbox => db;

    // By name without the version: an event saved before an upgrade is still on its way after it.
    private static readonly string RegistrationChangedName = typeof(RegistrationChanged).FullName + ",";

    public async Task<IReadOnlyList<RegistrationChanged>> GetUndeliveredRegistrationChangesAsync(CancellationToken ct) =>
        (await db.Outbox.AsNoTracking().Where(m => m.DispatchedAt == null && m.Type.StartsWith(RegistrationChangedName)).OrderBy(m => m.Id).Select(m => m.Payload).ToListAsync(ct))
            .Select(p => JsonSerializer.Deserialize<RegistrationChanged>(p, OutboxDbContextBase.JsonOptions)!).ToList();

    public Task<GameNight?> GetAsync(GameNightId id, CancellationToken ct) => db.GameNights.FirstOrDefaultAsync(n => n.Id == id, ct);

    public Task<GameNight?> GetCurrentAsync(DateOnly today, CancellationToken ct) =>
        db.GameNights.Where(n => n.Status == GameNightStatus.Open && n.Date >= today).OrderBy(n => n.Date).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<GameNight>> GetOpenAsync(CancellationToken ct) =>
        await db.GameNights.Where(n => n.Status == GameNightStatus.Open).ToListAsync(ct);

    public async Task<IReadOnlyList<(GameNightId Id, string? SelectionMode, string? TableBuilding)>> GetOpenOrRestorableAsync(DateOnly today, CancellationToken ct) =>
        (await db.GameNights.Where(n => n.Status == GameNightStatus.Open || (n.Status == GameNightStatus.Cancelled && n.Date >= today))
            .OrderBy(n => n.Date).ThenBy(n => n.StartTime)
            .Select(n => new { n.Id, n.SelectionMode, n.TableBuilding }).ToListAsync(ct))
            .Select(n => (n.Id, n.SelectionMode, n.TableBuilding)).ToList();

    public async Task<IReadOnlyList<GameNight>> GetBeforeAsync(DateOnly day, CancellationToken ct) =>
        await db.GameNights.Where(n => n.Date < day).ToListAsync(ct);

    public async Task<IReadOnlyList<GameNight>> GetManyAsync(IReadOnlyCollection<GameNightId> ids, CancellationToken ct) =>
        await db.GameNights.Where(n => ids.Contains(n.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<GameNight>> GetWithPersonAsync(PersonId person, CancellationToken ct) =>
        await db.GameNights.Where(n => n.Registrations.Any(r => r.PersonId == person) || n.WaitingList.Any(r => r.PersonId == person)).ToListAsync(ct);

    public void Add(GameNight night) => db.GameNights.Add(night);

    public async Task<IReadOnlyList<GameNight>> GetOnDateAsync(DateOnly date, CancellationToken ct) =>
        await db.GameNights.Where(n => n.Date == date).ToListAsync(ct);

    public async Task<IReadOnlyList<GameNight>> GetOfSeriesAsync(Guid seriesId, CancellationToken ct) =>
        await db.GameNights.Where(n => n.SeriesId == seriesId).ToListAsync(ct);

    public async Task<IReadOnlyList<GameNightSeries>> GetSeriesAsync(CancellationToken ct) => await db.Series.ToListAsync(ct);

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
