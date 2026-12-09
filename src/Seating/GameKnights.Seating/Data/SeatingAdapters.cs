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
        });
    }
}

public sealed class SeatingRepository(SeatingDbContext db) : ISeatingRepository
{
    public IOutbox Outbox => db;

    public Task<SeatingPlan?> GetAsync(GameNightId night, CancellationToken ct) => db.Plans.FirstOrDefaultAsync(p => p.GameNightId == night, ct);

    public async Task<IReadOnlyList<SeatingPlan>> GetAllAsync(CancellationToken ct) => await db.Plans.ToListAsync(ct);

    public void Add(SeatingPlan plan) => db.Plans.Add(plan);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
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
        services.AddScoped<IDomainEventHandler<GamesChosen>, LayOutTablesForChosenGames>();
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.PeopleMerged>, RepointMergedSeats>();
        return services;
    }
}
