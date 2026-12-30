using System.Text.Json;
using GameKnights.People.Contracts;
using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.Domain.Phases;
using GameKnights.Selection.Domain.Settings;
using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.Data;

public sealed class SelectionDbContext(DbContextOptions<SelectionDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "selection";

    public DbSet<Phase> Phases => Set<Phase>();
    public DbSet<Nomination> Nominations => Set<Nomination>();
    public DbSet<Ballot> Ballots => Set<Ballot>();
    public DbSet<NightSettings> NightSettings => Set<NightSettings>();
    public DbSet<RememberedMark> RememberedMarks => Set<RememberedMark>();
    public DbSet<ClubSelectionDefaults> ClubDefaults => Set<ClubSelectionDefaults>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    private static readonly ValueComparer<List<GameId>> ListComparer = new(
        (a, b) => a!.SequenceEqual(b!),
        v => v.Aggregate(0, (h, g) => HashCode.Combine(h, g.GetHashCode())),
        v => v.ToList());

    private static Dictionary<GameId, TeachAnswer> TeachFromJson(string v) =>
        string.IsNullOrEmpty(v)
            ? []
            : (JsonSerializer.Deserialize<Dictionary<string, string>>(v) ?? [])
                .Where(kv => Guid.TryParse(kv.Key, out _) && Enum.TryParse<TeachAnswer>(kv.Value, out _))
                .ToDictionary(kv => new GameId(Guid.Parse(kv.Key)), kv => Enum.Parse<TeachAnswer>(kv.Value));

    private static string ToJson(List<GameId> v) => JsonSerializer.Serialize(v.Select(g => g.Value));

    private static List<GameId> FromJson(string v) =>
        (JsonSerializer.Deserialize<List<Guid>>(v) ?? []).Select(g => new GameId(g)).ToList();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Phase>(e =>
        {
            e.ToTable(TableName("Phase"));
            e.HasKey(p => p.Id);
            e.Property(p => p.Kind).HasMaxLength(16);
            e.Property(p => p.Announced).HasConversion<string>().HasMaxLength(16);
            e.Property(p => p.Reminders).HasMaxLength(64);
            e.Property(p => p.RemindersSent).HasMaxLength(64);
            e.Ignore(p => p.ReminderMinutes);
            e.HasIndex(p => new { p.GameNightId, p.Kind }).IsUnique();
        });
        modelBuilder.Entity<Nomination>(e =>
        {
            e.ToTable(TableName("Nomination"));
            e.HasKey(n => n.Id);
            e.HasIndex(n => n.GameNightId);
            // FR-019: a host's games on a night each have their own number; a withdrawn one holds none.
            e.HasIndex(n => new { n.GameNightId, n.HostPersonId, n.Number }).IsUnique().HasFilter("\"Withdrawn\" = 0");
            e.Property(n => n.Teaching).HasConversion<string>().HasMaxLength(16);
            e.Property(n => n.TutorialLink).HasMaxLength(500);
            e.Ignore(n => n.Expansions);
            e.Property<List<NominationExpansion>>("_expansions")
                .HasColumnName("Expansions")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<NominationExpansion>>(v, (JsonSerializerOptions?)null) ?? new List<NominationExpansion>(),
                    new ValueComparer<List<NominationExpansion>>((a, b) => a!.SequenceEqual(b!), v => v.Count, v => v.ToList()))
                .HasMaxLength(4000);
        });
        modelBuilder.Entity<Ballot>(e =>
        {
            e.ToTable(TableName("Ballot"));
            e.HasKey(b => b.Id);
            e.HasIndex(b => new { b.GameNightId, b.PersonId }).IsUnique();
            e.Property(b => b.Channel).HasConversion<string>().HasMaxLength(16);
            e.Property(b => b.PreferredComplexity).HasConversion<string>().HasMaxLength(16);
            e.Ignore(b => b.IsDefault);
            e.Ignore(b => b.Teach);
            e.Property<Dictionary<GameId, TeachAnswer>>("_teach")
                .HasColumnName("Teach")
                .HasConversion(
                    v => JsonSerializer.Serialize(v.ToDictionary(kv => kv.Key.Value.ToString(), kv => kv.Value.ToString()), (JsonSerializerOptions?)null),
                    v => TeachFromJson(v),
                    new ValueComparer<Dictionary<GameId, TeachAnswer>>(
                        (a, b) => a!.Count == b!.Count && a.All(kv => b.ContainsKey(kv.Key) && b[kv.Key] == kv.Value),
                        v => v.Count,
                        v => v.ToDictionary(kv => kv.Key, kv => kv.Value)))
                .HasMaxLength(4000);
            e.Ignore(b => b.Ranks);
            e.Ignore(b => b.Ok);
            e.Ignore(b => b.No);
            foreach (var (field, column) in new[] { ("_ranks", "Ranks"), ("_ok", "Ok"), ("_no", "No") })
            {
                e.Property<List<GameId>>(field)
                    .HasColumnName(column)
                    .HasConversion(v => ToJson(v), v => FromJson(v), ListComparer)
                    .HasMaxLength(4000);
            }
        });
        modelBuilder.Entity<NightSettings>(e =>
        {
            e.ToTable(TableName("NightSettings"));
            e.HasKey(s => s.GameNightId);
            e.Property(s => s.Mode).HasMaxLength(64);
        });
        modelBuilder.Entity<RememberedMark>(e =>
        {
            // FR-101-12: a member's last OK or Not for me on each game, never shown to others.
            e.ToTable(TableName("RememberedMarks"));
            e.HasKey(m => m.Id);
            e.HasIndex(m => new { m.PersonId, m.GameId }).IsUnique();
            e.Property(m => m.Mark).HasConversion<string>().HasMaxLength(8);
        });
        modelBuilder.Entity<ClubSelectionDefaults>(e =>
        {
            e.ToTable(TableName("ClubSelectionDefaults"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Mode).HasMaxLength(64);
        });
        MapMergeRecords(modelBuilder);
    }
}

public sealed class SelectionRepository(SelectionDbContext db, RequestReads? reads = null) : ISelectionRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public IOutbox Outbox => db;

    public Task<IReadOnlyList<Phase>> GetPhasesAsync(GameNightId night, CancellationToken ct) => GetPhasesAsync([night], ct);

    // Each list of nights goes to SQLite as one JSON parameter, so no number of nights is too many for one query.
    public Task<IReadOnlyList<Phase>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        _reads.RowsAsync(this, nights, ids => db.Phases.Where(p => EF.Parameter(ids.ToList()).Contains(p.GameNightId)).ToListAsync(ct), p => p.GameNightId);

    public Task<IReadOnlyList<Nomination>> GetNominationsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        _reads.RowsAsync(this, nights, ids => db.Nominations.Where(n => EF.Parameter(ids.ToList()).Contains(n.GameNightId)).ToListAsync(ct), n => n.GameNightId);

    public Task<IReadOnlyList<Ballot>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        _reads.RowsAsync(this, nights, ids => db.Ballots.Where(b => EF.Parameter(ids.ToList()).Contains(b.GameNightId)).ToListAsync(ct), b => b.GameNightId);

    public Task<IReadOnlyList<NightSettings>> GetNightSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        _reads.RowsAsync(this, nights, ids => db.NightSettings.Where(s => EF.Parameter(ids.ToList()).Contains(s.GameNightId)).ToListAsync(ct), s => s.GameNightId);

    public async Task<IReadOnlyList<Phase>> GetUnsettledPhasesAsync(CancellationToken ct) =>
        await db.Phases.Where(p => p.Announced != PhaseState.Closed || !p.Locked).ToListAsync(ct);

    public void AddPhase(Phase phase) => db.Phases.Add(phase);

    public Task<IReadOnlyList<Nomination>> GetNominationsAsync(GameNightId night, CancellationToken ct) => GetNominationsAsync([night], ct);

    public void AddNomination(Nomination nomination) => db.Nominations.Add(nomination);

    public Task<IReadOnlyList<Ballot>> GetBallotsAsync(GameNightId night, CancellationToken ct) => GetBallotsAsync([night], ct);

    public Task<Ballot?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) =>
        _reads.OnceAsync(this, (night, person), () => db.Ballots.FirstOrDefaultAsync(b => b.GameNightId == night && b.PersonId == person, ct));

    public void AddBallot(Ballot ballot) => db.Ballots.Add(ballot);

    public async Task<NightSettings?> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => await GetNightSettingsAsync([night], ct) is [var settings] ? settings : null;

    public async Task<IReadOnlySet<GameNightId>> GetNightsWithSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => nights.Count == 0
        ? new HashSet<GameNightId>()
        : (await db.NightSettings.Where(s => nights.Contains(s.GameNightId)).Select(s => s.GameNightId).ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlySet<GameNightId>> GetNightsWithCompleteOwnPointsPerRankAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => nights.Count == 0
        ? new HashSet<GameNightId>()
        : (await db.NightSettings
            .Where(s => nights.Contains(s.GameNightId) && s.PointsFirst != null && s.PointsSecond != null && s.PointsThird != null && s.PointsOk != null)
            .Select(s => s.GameNightId).ToListAsync(ct)).ToHashSet();

    public async Task<NightSettings> AddNightSettingsOnceAsync(NightSettings settings, CancellationToken ct)
    {
        if (db.NightSettings.Local.FirstOrDefault(s => s.GameNightId == settings.GameNightId) is { } tracked)
        {
            return tracked;
        }

        db.NightSettings.Add(settings);
        try
        {
            await db.SaveChangesAsync(ct);
            return settings;
        }
        catch (DbUpdateException)
        {
            // Taken meanwhile by another scope: keep that one; anything else is a real failure.
            db.Entry(settings).State = EntityState.Detached;
            return await db.NightSettings.FirstOrDefaultAsync(s => s.GameNightId == settings.GameNightId, ct) ?? throw new InvalidOperationException("The night's settings could not be saved.");
        }
    }

    public async Task<ClubSelectionDefaults?> GetClubDefaultsAsync(CancellationToken ct) =>
        db.HeldRow<ClubSelectionDefaults>() ?? await db.ClubDefaults.FirstOrDefaultAsync(ct);

    public void AddClubDefaults(ClubSelectionDefaults defaults) => db.ClubDefaults.Add(defaults);

    public async Task<IReadOnlyList<Ballot>> GetBallotsOfAsync(PersonId person, CancellationToken ct) =>
        await db.Ballots.Where(b => b.PersonId == person).ToListAsync(ct);

    public void RemoveBallot(Ballot ballot) => db.Ballots.Remove(ballot);

    public async Task<IReadOnlyList<RememberedMark>> GetRememberedMarksAsync(PersonId person, CancellationToken ct) =>
        await db.RememberedMarks.Where(m => m.PersonId == person).ToListAsync(ct);

    public void AddRememberedMark(RememberedMark mark) => db.RememberedMarks.Add(mark);

    public void RemoveRememberedMark(RememberedMark mark) => db.RememberedMarks.Remove(mark);

    public async Task<IReadOnlyList<Nomination>> GetNominationsOfAsync(PersonId person, CancellationToken ct) =>
        await db.Nominations.Where(n => n.HostPersonId == person || n.CopyOwnerPersonId == person).ToListAsync(ct);

    public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => db.InTurnAsync(change, ct);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

public static class SelectionModule
{
    public static IServiceCollection AddSelectionModule(this IServiceCollection services)
    {
        services.AddScoped<ISelectionRepository, SelectionRepository>();
        services.AddScoped<SelectionContext>();
        // Each slot's options by name; the hosts register the options themselves.
        services.TryAddSingleton(typeof(OptionRegistry<>));
        services.AddScoped<NightSettingsSnapshot>();
        services.AddScoped<NightPhaseList>();
        services.AddScoped<PhaseMessageOwners>();
        services.AddScoped<SelectionOptions>();
        services.AddScoped<ISelectionQueries, SelectionQueries>();
        services.AddScoped<IRankOfferedGames, RankOfferedGames>();
        services.AddScoped<INominate, Nominate>();
        services.AddScoped<IRecordPastSelection, RecordPastSelection>();
        services.AddScoped<IControlPhases, ControlPhases>();
        services.AddScoped<ILockPhases, LockPhases>();
        services.AddScoped<IAdvanceDuePhases, AdvanceDuePhases>();
        services.AddScoped<IDomainEventHandler<GameNightOpened>, SetUpPhases>();
        services.AddScoped<INightPhaseState, NightPhaseState>();
        // #113: a host the night had no place for by the time they were signed up: their games come back off it.
        services.AddScoped<IDomainEventHandler<HostRegistrationRefused>, TakeBackUnplacedHostsGames>();
        services.AddScoped<IDomainEventHandler<RegistrationChanged>, RemoveChoicesOnWithdrawal>();
        services.AddScoped<IDomainEventHandler<GameNightOpened>, TakeNightSettings>();
        // #117: the club's default selection mode is Selection's, copied from Membership first.
        services.AddScoped<ISetClubSelectionDefaults, SetClubSelectionDefaults>();
        services.AddScoped<GameKnights.SharedKernel.Application.IUpgradeStep, CopyClubSelectionDefaults>();
        // #120 FR-006: a nomination pending from the old code still signs its host up.
        services.AddScoped<GameKnights.SharedKernel.Application.IUpgradeStep, RaisePendingHostNominated>();
        services.AddScoped<IMergeRecords<Ballot>>(sp => new MergeRecords<Ballot>(sp.GetRequiredService<SelectionDbContext>()));
        services.AddScoped<IDomainEventHandler<PeopleMerged>, RepointMergedSelection>();
        services.AddScoped<IDomainEventHandler<NameClaimUndone>, UndoMergedSelection>();
        return services;
    }
}
