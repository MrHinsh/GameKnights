using System.Text.Json;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Data;

public sealed class SeatingDbContext(DbContextOptions<SeatingDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "seating";

    public DbSet<SeatingPlan> Plans => Set<SeatingPlan>();

    public DbSet<PlacementSetting> PlacementSettings => Set<PlacementSetting>();

    /// <summary>Build tables' History (data-model.md TablesBuild, T280): every build kept, none purged (NM-42 undecided).</summary>
    public DbSet<TablesBuild> Builds => Set<TablesBuild>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    /// <summary>How a table is stored: one JSON array of tables per draft or published copy.</summary>
    private sealed record TableRow(int TableNo, Guid GameId, Guid Host, int MinPlayers, int MaxPlayers, List<Guid> Seats);

    internal static string ToJson(List<Table>? tables) => tables is null
        ? "null"
        : JsonSerializer.Serialize(tables.Select(t => new TableRow(t.TableNo, t.GameId.Value, t.Host.Value, t.MinPlayers, t.MaxPlayers, t.Seats.Select(p => p.Value).ToList())));

    internal static List<Table>? FromJson(string json) =>
        JsonSerializer.Deserialize<List<TableRow>?>(json)?
            .Select(r => new Table(r.TableNo, new GameId(r.GameId), new PersonId(r.Host), r.MinPlayers, r.MaxPlayers, r.Seats.Select(p => new PersonId(p))))
            .ToList();

    private static readonly ValueComparer<List<Table>?> TablesComparer = new(
        (a, b) => ToJson(a) == ToJson(b),
        v => ToJson(v).GetHashCode(StringComparison.Ordinal),
        v => FromJson(ToJson(v)));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<PlacementSetting>(e =>
        {
            e.ToTable(TableName("PlacementSetting"));
            e.HasKey(s => s.Key);
            e.Property(s => s.Key).HasMaxLength(200);
        });
        modelBuilder.Entity<SeatingPlan>(e =>
        {
            e.ToTable(TableName("SeatingPlan"));
            e.HasKey(p => p.Id);
            e.HasIndex(p => p.GameNightId).IsUnique();
            e.Ignore(p => p.Draft);
            e.Ignore(p => p.Published);
            e.Ignore(p => p.HasUnpublishedChanges);
            e.Ignore(p => p.DraftView);
            e.Ignore(p => p.PublishedView);
            e.Property<List<Table>?>("_draft").HasColumnName("Draft")
                .HasConversion(v => ToJson(v), v => FromJson(v) ?? new List<Table>(), TablesComparer).IsRequired();
            e.Property<List<Table>?>("_published").HasColumnName("Published")
                .HasConversion(v => ToJson(v), v => FromJson(v), TablesComparer);
            e.Ignore(p => p.Proposals);
            e.Property<List<Proposal>>("_proposals").HasColumnName("Proposals")
                .HasConversion(v => ProposalsToJson(v), v => ProposalsFromJson(v), ProposalsComparer).IsRequired();
            e.Property(p => p.Points).HasConversion(v => PointsToText(v), v => PointsFromText(v));
        });
        modelBuilder.Entity<TablesBuild>(e =>
        {
            e.ToTable(TableName("TablesBuild"));
            e.HasKey(b => b.Id);
            e.HasIndex(b => new { b.NightId, b.At });
            e.Property(b => b.Method).HasMaxLength(40);
            e.Ignore(b => b.Draft);
            e.Property<List<TableDto>>("_draft").HasColumnName("Draft")
                .HasConversion(v => DraftToJson(v), v => DraftFromJson(v), DraftComparer).IsRequired();
        });
        MapMergeRecords(modelBuilder);
    }

    internal static string DraftToJson(List<TableDto> v) => JsonSerializer.Serialize(v.Select(Row));

    internal static List<TableDto> DraftFromJson(string json) =>
        (string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<List<TableRow>>(json))?.Select(Dto).ToList() ?? [];

    private static readonly ValueComparer<List<TableDto>> DraftComparer = new(
        (a, b) => DraftToJson(a!) == DraftToJson(b!),
        v => DraftToJson(v).GetHashCode(StringComparison.Ordinal),
        v => v.ToList());

    /// <summary>A proposal as stored; <see cref="Snapshot"/> is absent from proposals built before #55, which read as null.</summary>
    private sealed record ProposalRow(Guid Id, string Strategy, int? GamesToRun, int Seed, DateTimeOffset At, List<TableRow> Tables, List<string> Warnings, bool Adopted = false,
        SnapshotRow? Snapshot = null);

    private sealed record SnapshotRow(RuleDataRow RuleData);

    private sealed record RuleDataRow(List<PairRow> KeepApart, List<Guid> Newcomers);

    private sealed record PairRow(Guid Id, Guid PersonA, Guid PersonB);

    private static SnapshotRow? Row(SeatingSnapshot? s) => s is null ? null : new(new(
        s.RuleData.KeepApart.Select(p => new PairRow(p.Id, p.PersonA.Value, p.PersonB.Value)).ToList(),
        s.RuleData.Newcomers.Select(p => p.Value).ToList()));

    private static SeatingSnapshot? Snapshot(SnapshotRow? r) => r?.RuleData is not { } d ? null : new(new(
        (d.KeepApart ?? []).Select(p => new KeepApartPairDto(p.Id, new PersonId(p.PersonA), new PersonId(p.PersonB))).ToList(),
        (d.Newcomers ?? []).Select(p => new PersonId(p)).ToList()));

    private static TableRow Row(TableDto t) => new(t.TableNo, t.GameId.Value, t.Host.Value, t.MinPlayers, t.MaxPlayers, t.Seats.Select(p => p.Value).ToList());

    private static TableDto Dto(TableRow r) =>
        new(r.TableNo, new GameId(r.GameId), new PersonId(r.Host), r.MinPlayers, r.MaxPlayers, r.Seats.Select(p => new PersonId(p)).ToList());

    internal static string ProposalsToJson(List<Proposal> v) =>
        JsonSerializer.Serialize(v.Select(p => new ProposalRow(p.Id, p.Strategy, p.GamesToRun, p.Seed, p.At, p.Tables.Select(Row).ToList(), p.Warnings.ToList(), p.Adopted, Row(p.Snapshot))));

    internal static List<Proposal> ProposalsFromJson(string json) =>
        (string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<List<ProposalRow>>(json))?
            .Select(r => new Proposal(r.Id, r.Strategy, r.GamesToRun, r.Seed, r.At, r.Tables.Select(Dto).ToList(), r.Warnings, r.Adopted, Snapshot(r.Snapshot)))
            .ToList() ?? [];

    private static readonly ValueComparer<List<Proposal>> ProposalsComparer = new(
        (a, b) => ProposalsToJson(a!) == ProposalsToJson(b!),
        v => ProposalsToJson(v).GetHashCode(StringComparison.Ordinal),
        v => v.ToList());

    /// <summary>A night's points as "first;second;third;ok", invariant; null for the club's.</summary>
    internal static string? PointsToText(PointsPerRank? p) => p is null
        ? null
        : string.Join(';', new[] { p.First, p.Second, p.Third, p.Ok }.Select(d => d.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    internal static PointsPerRank? PointsFromText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var d = text.Split(';').Select(s => decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        return new PointsPerRank(d[0], d[1], d[2], d[3]);
    }
}

public sealed class SeatingRepository(SeatingDbContext db, RequestReads? reads = null) : ISeatingRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public IOutbox Outbox => db;

    public Task<SeatingPlan?> GetAsync(GameNightId night, CancellationToken ct) =>
        _reads.OnceAsync(this, night, () => db.Plans.FirstOrDefaultAsync(p => p.GameNightId == night, ct));

    public async Task<IReadOnlyList<SeatingPlan>> GetAllAsync(CancellationToken ct) => await db.Plans.ToListAsync(ct);

    private IQueryable<SeatingPlan> Published(IReadOnlyCollection<GameNightId> nights) =>
        db.Plans.AsNoTracking().Where(p => EF.Parameter(nights.ToList()).Contains(p.GameNightId) && EF.Property<List<Table>?>(p, "_published") != null);

    public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Table>>> GetPublishedAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        _reads.ForEachAsync<GameNightId, IReadOnlyList<Table>>(this, nights, async ids =>
            (await Published(ids).Select(p => new { p.GameNightId, Tables = EF.Property<List<Table>?>(p, "_published") }).ToListAsync(ct))
                .Where(p => p.Tables is not null).ToDictionary(p => p.GameNightId, p => (IReadOnlyList<Table>)p.Tables!));

    public Task<int?> CountPublishedTablesAsync(GameNightId night, CancellationToken ct) =>
        // The published tables are one JSON column, so they are counted there.
        _reads.OnceAsync(this, night, async () => (await db.Database.SqlQuery<int?>($"""
            SELECT json_array_length("Published") AS "Value" FROM "seating_SeatingPlan" WHERE "GameNightId" = {night.Value}
            """).ToListAsync(ct)).SingleOrDefault());

    public Task<PointsPerRank?> GetPointsAsync(GameNightId night, CancellationToken ct) =>
        _reads.OnceAsync(this, night, () => db.Plans.AsNoTracking().Where(p => p.GameNightId == night).Select(p => p.Points).FirstOrDefaultAsync(ct));

    public async Task<IReadOnlySet<GameNightId>> GetNightsWithPublishedTablesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        nights.Count == 0 ? new HashSet<GameNightId>() : (await Published(nights).Select(p => p.GameNightId).ToListAsync(ct)).ToHashSet();

    public void Add(SeatingPlan plan) => db.Plans.Add(plan);

    public async Task<SeatingPlan> GetOrStartAsync(GameNightId night, CancellationToken ct)
    {
        if (await GetAsync(night, ct) is { } found)
        {
            return found;
        }

        // Saved at once, so a second request opening the same night's first plan meets the unique night and reads
        // this one back rather than failing.
        var plan = SeatingPlan.Start(night);
        db.Plans.Add(plan);
        try
        {
            await db.SaveChangesAsync(ct);
            return plan;
        }
        catch (DbUpdateException)
        {
            db.Entry(plan).State = EntityState.Detached;
            if (await GetAsync(night, ct) is not { } saved)
            {
                throw;
            }

            return saved;
        }
    }

    /// <summary>A History entry as it is counted in the database: the draft is one JSON column, so its tables are counted there.</summary>
    private sealed record BuildRow(Guid Id, DateTimeOffset At, Guid By, string Method, int SeatedCount, int ProblemCount, int Tables, Guid? RestoredFrom);

    public async Task<IReadOnlyList<TablesBuildDto>> GetBuildsAsync(GameNightId night, CancellationToken ct) =>
        // SQLite cannot order by DateTimeOffset in SQL.
        (await db.Database.SqlQuery<BuildRow>($"""
            SELECT "Id", "At", "By", "Method", "SeatedCount", "ProblemCount", COALESCE(json_array_length(NULLIF("Draft", '')), 0) AS "Tables", "RestoredFrom"
            FROM "seating_TablesBuild" WHERE "NightId" = {night.Value}
            """).ToListAsync(ct))
            .OrderByDescending(b => b.At)
            .Select(b => new TablesBuildDto(b.Id, b.At, new PersonId(b.By), b.Method, b.SeatedCount, b.ProblemCount, b.Tables, b.RestoredFrom)).ToList();

    public Task<TablesBuild?> GetBuildAsync(GameNightId night, Guid build, CancellationToken ct) =>
        db.Builds.FirstOrDefaultAsync(b => b.Id == build && b.NightId == night, ct);

    public void AddBuild(TablesBuild build) => db.Builds.Add(build);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Placement rule data: one row per key (FR-043).</summary>
public sealed class PlacementSettingsRepository(SeatingDbContext db, IServiceScopeFactory? scopes = null, RequestReads? reads = null) : IPlacementSettingsRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public IOutbox Outbox => db;

    /// <summary>Loaded and tracked, so changes not saved yet are read back (Local leaves out removed rows).</summary>
    private Task<bool> LoadAsync(CancellationToken ct) => _reads.OnceAsync(this, null, async () =>
    {
        await db.PlacementSettings.LoadAsync(ct);
        return true;
    });

    public async Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct)
    {
        await LoadAsync(ct);
        return db.PlacementSettings.Local.ToDictionary(s => s.Key, s => s.Value);
    }

    public async Task<string> AddOnceAsync(string key, string value, CancellationToken ct)
    {
        await LoadAsync(ct);
        if (db.PlacementSettings.Local.FirstOrDefault(s => s.Key == key) is { } tracked)
        {
            return tracked.Value;
        }

        // Saved in its own context, so the caller's unsaved changes (a plan and its event) are never committed part-way.
        using var scope = scopes?.CreateScope();
        var own = scope?.ServiceProvider.GetRequiredService<SeatingDbContext>() ?? db;
        var row = new PlacementSetting(key, value);
        own.PlacementSettings.Add(row);
        string kept;
        try
        {
            await own.SaveChangesAsync(ct);
            kept = value;
        }
        catch (DbUpdateException)
        {
            // Added meanwhile by another scope: keep that one; anything else is a real failure.
            own.Entry(row).State = EntityState.Detached;
            kept = (await own.PlacementSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key, ct))?.Value
                ?? throw new InvalidOperationException("The night's table building could not be saved.");
        }

        // Read back into this context, as saved, so later reads in this scope see it and nothing of it is saved again.
        if (own != db)
        {
            await db.PlacementSettings.Where(s => s.Key == key).LoadAsync(ct);
        }

        return kept;
    }

    public async Task SetAsync(string key, string? value, CancellationToken ct)
    {
        await LoadAsync(ct);
        var row = db.PlacementSettings.Local.FirstOrDefault(s => s.Key == key);
        if (value is null)
        {
            if (row is not null)
            {
                db.PlacementSettings.Remove(row);
            }
        }
        else if (row is null)
        {
            db.PlacementSettings.Add(new PlacementSetting(key, value));
        }
        else
        {
            row.Set(value);
        }
    }

    public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => db.InTurnAsync(change, ct);

    /// <summary>
    /// Saves; a night's fixed value (a <c>night:</c> key) is insert-once (#117): one another scope saved meanwhile is
    /// kept, this one dropped, and the rest saved, so a save never fails because a read fixed the same night first.
    /// </summary>
    public async Task SaveAsync(CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await db.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                var added = db.ChangeTracker.Entries<PlacementSetting>()
                    .Where(e => e.State == EntityState.Added && e.Entity.Key.StartsWith("night:", StringComparison.Ordinal)).ToList();
                var keys = added.Select(e => e.Entity.Key).ToList();
                var taken = await db.PlacementSettings.AsNoTracking().Where(s => keys.Contains(s.Key)).Select(s => s.Key).ToListAsync(ct);
                var dropped = added.Where(e => taken.Contains(e.Entity.Key)).ToList();
                if (dropped.Count == 0)
                {
                    throw;
                }

                foreach (var entry in dropped)
                {
                    entry.State = EntityState.Detached;
                }

                await db.PlacementSettings.Where(s => taken.Contains(s.Key)).LoadAsync(ct);
            }
        }
    }
}

public static class SeatingModule
{
    public static IServiceCollection AddSeatingModule(this IServiceCollection services)
    {
        services.AddScoped<ISeatingRepository, SeatingRepository>();
        // Each slot's options by name; the hosts register the options themselves.
        services.TryAddSingleton(typeof(OptionRegistry<>));
        services.AddScoped<SeatingOptions>();
        services.AddScoped<ISeatingQueries, SeatingQueries>();
        services.AddScoped<IArrangeSeating, ArrangeSeating>();
        services.AddScoped<IPlacementSettingsRepository>(sp => new PlacementSettingsRepository(sp.GetRequiredService<SeatingDbContext>(), sp.GetRequiredService<IServiceScopeFactory>(), sp.GetService<RequestReads>()));
        services.AddScoped<OfferedGameWeights>();
        services.AddScoped<ManagePlacementRules>();
        services.AddScoped<IManagePlacementRules>(sp => sp.GetRequiredService<ManagePlacementRules>());
        // The rule data a proposal is built with (#55, FR-005), from the same placement rules in the scope.
        services.AddScoped<IProposalRuleData>(sp => sp.GetRequiredService<ManagePlacementRules>());
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.PeopleMerged>, RepointPlacementData>();
        services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.GameNightOpened>, RecordNightSeries>();
        services.AddScoped<GameKnights.SharedKernel.Application.IUpgradeStep, FreezeOpenNightPolicies>();
        // #117: the club's table building defaults are Seating's. Copied from Membership first, then the open nights
        // Seating has fixed no strategy for are filled; each night is fixed when it opens.
        services.AddScoped<ISetClubTableBuildingDefaults, SetClubTableBuildingDefaults>();
        services.AddScoped<GameKnights.SharedKernel.Application.IUpgradeStep, CopyClubTableBuildingDefaults>();
        services.AddScoped<GameKnights.SharedKernel.Application.IUpgradeStep, FillNightTableBuilding>();
        services.AddScoped<IDomainEventHandler<GameKnights.GameNights.Contracts.GameNightOpened>, FixNightTableBuilding>();
        services.AddScoped<IRecordPastTables, RecordPastTables>();
        services.AddScoped<IDomainEventHandler<TablesPublished>, ClosePhasesWhenTablesPublished>();
        services.AddScoped<IMergeRecords<SeatingPlan>>(sp => new MergeRecords<SeatingPlan>(sp.GetRequiredService<SeatingDbContext>()));
        services.AddScoped<IMergeRecords<RepointPlacementData>>(sp => new MergeRecords<RepointPlacementData>(sp.GetRequiredService<SeatingDbContext>()));
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.PeopleMerged>, RepointMergedSeats>();
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.NameClaimUndone>, UndoMergedSeats>();
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.NameClaimUndone>, UndoMergedPlacementData>();
        return services;
    }
}
