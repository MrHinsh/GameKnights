using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using GameKnights.Stats.Application;
using GameKnights.Stats.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Stats.Data;

/// <summary>One stored stats sheet: the club's (no person) or one member's, for a year or all time, as JSON.</summary>
public sealed class StatsSheet
{
    public Guid Id { get; set; }
    public string Period { get; set; } = "";
    /// <summary>Null for the club's sheet.</summary>
    public Guid? PersonId { get; set; }
    public string Json { get; set; } = "";
    public DateTimeOffset ComputedAt { get; set; }
    /// <summary>Which sheet: empty for the club's or a member's stats, <see cref="CollectionKind"/> for a member's My collection.</summary>
    public string Kind { get; set; } = "";

    public const string CollectionKind = "collection";
}

/// <summary>A stamp of a source the stats were last computed from (the members' collections).</summary>
public sealed class StatsSource
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
}

/// <summary>A period a change has made out of date.</summary>
public sealed class StaleStats
{
    public string Period { get; set; } = "";
    public DateTimeOffset MarkedAt { get; set; }
}

public sealed class StatsDbContext(DbContextOptions<StatsDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "stats";

    public DbSet<StatsSheet> Sheets => Set<StatsSheet>();
    public DbSet<StaleStats> Stale => Set<StaleStats>();
    public DbSet<StatsSource> Sources => Set<StatsSource>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<StatsSheet>(e =>
        {
            e.ToTable(TableName("StatsSheet"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.Period).HasMaxLength(10);
            e.Property(s => s.Kind).HasMaxLength(20).HasDefaultValue("");
            e.HasIndex(s => new { s.Period, s.PersonId, s.Kind }).IsUnique();
        });
        modelBuilder.Entity<StatsSource>(e =>
        {
            e.ToTable(TableName("StatsSource"));
            e.HasKey(s => s.Name);
            e.Property(s => s.Name).HasMaxLength(20);
            e.Property(s => s.Version).HasMaxLength(100);
        });
        modelBuilder.Entity<StaleStats>(e =>
        {
            e.ToTable(TableName("StaleStats"));
            e.HasKey(s => s.Period);
            e.Property(s => s.Period).HasMaxLength(10);
        });
    }
}

public sealed class StatsStore(StatsDbContext db) : IStatsStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ClubStatsView?> GetClubAsync(string period, CancellationToken ct) =>
        await db.Sheets.AsNoTracking().FirstOrDefaultAsync(s => s.Period == period && s.PersonId == null && s.Kind == "", ct) is { } s
            ? JsonSerializer.Deserialize<ClubStatsView>(s.Json, Json)! with { UpdatedAt = s.ComputedAt }
            : null;

    public async Task<MyStatsView?> GetMemberAsync(PersonId person, string period, CancellationToken ct) =>
        await db.Sheets.AsNoTracking().FirstOrDefaultAsync(s => s.Period == period && s.PersonId == person.Value && s.Kind == "", ct) is { } s
            ? JsonSerializer.Deserialize<MyStatsView>(s.Json, Json)! with { UpdatedAt = s.ComputedAt }
            : null;

    public async Task<IReadOnlyList<int>> GetYearsAsync(CancellationToken ct) =>
        [.. (await db.Sheets.AsNoTracking().Where(s => s.PersonId == null && s.Period != StatsPeriod.AllTime).Select(s => s.Period).ToListAsync(ct))
            .Select(p => int.Parse(p, System.Globalization.CultureInfo.InvariantCulture)).OrderDescending()];

    public Task<bool> AnyAsync(CancellationToken ct) => db.Sheets.AnyAsync(s => s.PersonId == null, ct);

    public async Task<IReadOnlyList<string>> GetPeriodsAsync(CancellationToken ct) =>
        await db.Sheets.AsNoTracking().Where(s => s.PersonId == null).Select(s => s.Period).ToListAsync(ct);

    public async Task ReplaceAsync(string period, ClubStatsView club, IReadOnlyDictionary<PersonId, MyStatsView> members, DateTimeOffset at, CancellationToken ct)
    {
        db.Sheets.RemoveRange(await db.Sheets.Where(s => s.Period == period && s.Kind == "").ToListAsync(ct));
        db.Sheets.Add(new StatsSheet { Id = Guid.NewGuid(), Period = period, Json = JsonSerializer.Serialize(club, Json), ComputedAt = at });
        foreach (var (person, mine) in members)
        {
            db.Sheets.Add(new StatsSheet { Id = Guid.NewGuid(), Period = period, PersonId = person.Value, Json = JsonSerializer.Serialize(mine, Json), ComputedAt = at });
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveAsync(string period, CancellationToken ct)
    {
        db.Sheets.RemoveRange(await db.Sheets.Where(s => s.Period == period).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkStaleAsync(IEnumerable<string> periods, DateTimeOffset at, CancellationToken ct)
    {
        foreach (var period in periods.Distinct())
        {
            if (await db.Stale.FindAsync([period], ct) is { } mark)
            {
                mark.MarkedAt = at;
            }
            else
            {
                db.Stale.Add(new StaleStats { Period = period, MarkedAt = at });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<MyCollectionStatsView?> GetCollectionAsync(PersonId person, string period, CancellationToken ct) =>
        await db.Sheets.AsNoTracking().FirstOrDefaultAsync(s => s.Period == period && s.PersonId == person.Value && s.Kind == StatsSheet.CollectionKind, ct) is { } s
            ? JsonSerializer.Deserialize<MyCollectionStatsView>(s.Json, Json)! with { UpdatedAt = s.ComputedAt }
            : null;

    public async Task ReplaceCollectionsAsync(string period, IReadOnlyDictionary<PersonId, MyCollectionStatsView> members, DateTimeOffset at, CancellationToken ct)
    {
        db.Sheets.RemoveRange(await db.Sheets.Where(s => s.Period == period && s.Kind == StatsSheet.CollectionKind).ToListAsync(ct));
        foreach (var (person, mine) in members)
        {
            db.Sheets.Add(new StatsSheet { Id = Guid.NewGuid(), Period = period, PersonId = person.Value, Kind = StatsSheet.CollectionKind, Json = JsonSerializer.Serialize(mine, Json), ComputedAt = at });
        }

        await db.SaveChangesAsync(ct);
    }

    private const string CollectionsSource = "collections";
    private const string CodeSource = "code";

    public Task<string?> GetCollectionsVersionAsync(CancellationToken ct) => GetSourceAsync(CollectionsSource, ct);

    public Task SetCollectionsVersionAsync(string version, CancellationToken ct) => SetSourceAsync(CollectionsSource, version, ct);

    public Task<string?> GetCodeVersionAsync(CancellationToken ct) => GetSourceAsync(CodeSource, ct);

    public Task SetCodeVersionAsync(string version, CancellationToken ct) => SetSourceAsync(CodeSource, version, ct);

    private async Task<string?> GetSourceAsync(string name, CancellationToken ct) =>
        (await db.Sources.AsNoTracking().FirstOrDefaultAsync(s => s.Name == name, ct))?.Version;

    private async Task SetSourceAsync(string name, string version, CancellationToken ct)
    {
        if (await db.Sources.FindAsync([name], ct) is { } source)
        {
            source.Version = version;
        }
        else
        {
            db.Sources.Add(new StatsSource { Name = name, Version = version });
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<(string Period, DateTimeOffset MarkedAt)>> GetStaleAsync(CancellationToken ct) =>
        [.. (await db.Stale.AsNoTracking().ToListAsync(ct)).Select(s => (s.Period, s.MarkedAt))];

    public async Task ClearStaleAsync(IReadOnlyList<(string Period, DateTimeOffset MarkedAt)> read, CancellationToken ct)
    {
        foreach (var (period, markedAt) in read)
        {
            // Compared in memory: SQLite can't compare DateTimeOffset in a query.
            if (await db.Stale.FindAsync([period], ct) is { } mark && mark.MarkedAt <= markedAt)
            {
                db.Stale.Remove(mark);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}

public static class StatsModule
{
    public static IServiceCollection AddStatsModule(this IServiceCollection services)
    {
        services.AddScoped<IStatsStore, StatsStore>();
        services.AddScoped<ReadClubHistory>();
        services.AddScoped<ReadClubCollections>();
        services.AddScoped<IRecomputeStats, RecomputeStats>();
        services.AddScoped<IStatsQueries, StatsQueries>();
        services.AddScoped<MarkStatsStale>();
        services.AddScoped<IDomainEventHandler<TablesPublished>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<PastNightRecorded>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<PastTablesRecorded>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<GameKnights.Selection.Contracts.PastSelectionRecorded>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<GameNightCancelled>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<GameNightRestored>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<GameNightMoved>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<PeopleMerged>>(sp => sp.GetRequiredService<MarkStatsStale>());
        services.AddScoped<IDomainEventHandler<NameClaimUndone>>(sp => sp.GetRequiredService<MarkStatsStale>());
        return services;
    }
}
