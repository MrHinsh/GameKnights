using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Library.Data;

/// <summary>A lease row: whoever holds it until it expires may call BGG.</summary>
public sealed class LeaseRow
{
    public string Name { get; set; } = "";
    public string Holder { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
}

public sealed class GamesDbContext(DbContextOptions<GamesDbContext> options) : OutboxDbContextBase(options)
{
    public override string Schema => "games";

    public DbSet<Game> Games => Set<Game>();
    public DbSet<LeaseRow> Leases => Set<LeaseRow>();
    public DbSet<MemberCollection> MemberCollections => Set<MemberCollection>();
    public DbSet<CollectionEntry> CollectionEntries => Set<CollectionEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => configurationBuilder.UseIdConverters();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Game>(e =>
        {
            e.ToTable(TableName("Game"));
            e.HasKey(g => g.Id);
            e.HasIndex(g => g.BggId).IsUnique();
            e.Property(g => g.Name).HasMaxLength(300);
            e.Property(g => g.ImageUrl).HasMaxLength(500);
            e.Property(g => g.Link).HasMaxLength(500);
            e.Property(g => g.TutorialLink).HasMaxLength(500);
            e.Ignore(g => g.Expansions);
            e.Property<List<ExpansionLink>>("_expansions")
                .HasColumnName("Expansions")
                .HasConversion(
                    v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                    v => System.Text.Json.JsonSerializer.Deserialize<List<ExpansionLink>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<ExpansionLink>(),
                    new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<ExpansionLink>>((a, b) => a!.SequenceEqual(b!), v => v.Count, v => v.ToList()));
            e.Ignore(g => g.Mechanisms);
            e.Property<List<string>>("_mechanisms")
                .HasColumnName("Mechanisms")
                .HasConversion(
                    v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                    v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>(),
                    new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<string>>((a, b) => a!.SequenceEqual(b!), v => v.Count, v => v.ToList()));
            e.Ignore(g => g.GameTypes);
            e.Property<List<string>>("_gameTypes")
                .HasColumnName("GameTypes")
                .HasMaxLength(300)
                .HasConversion(
                    v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                    v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>(),
                    new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<string>>((a, b) => a!.SequenceEqual(b!), v => v.Count, v => v.ToList()));
            e.Property(g => g.Description).HasMaxLength(Game.DescriptionLength);
            e.Property(g => g.Weight).HasPrecision(4, 2);
            e.Property(g => g.BggRating).HasPrecision(4, 2);
        });
        modelBuilder.Entity<MemberCollection>(e =>
        {
            e.ToTable(TableName("MemberCollection"));
            e.HasKey(c => c.PersonId);
            e.Property(c => c.BggUsername).HasMaxLength(50);
            e.Property(c => c.State).HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.Problem).HasMaxLength(500);
            e.HasIndex(c => c.DueAt);
            e.HasMany(c => c.Entries).WithOne().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(c => c.Entries).HasField("_entries").UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        modelBuilder.Entity<CollectionEntry>(e =>
        {
            e.ToTable(TableName("CollectionEntry"));
            e.HasKey(x => new { x.PersonId, x.BggId });
            e.HasIndex(x => x.BggId);
            e.Property(x => x.Name).HasMaxLength(300);
        });
        modelBuilder.Entity<LeaseRow>(e =>
        {
            e.ToTable(TableName("Lease"));
            e.HasKey(l => l.Name);
        });
        MapMergeRecords(modelBuilder);
    }
}

public sealed class GameRepository(GamesDbContext db) : IGameRepository
{
    public IOutbox Outbox => db;

    public Task<Game?> GetAsync(GameId id, CancellationToken ct) => db.Games.FirstOrDefaultAsync(g => g.Id == id, ct);

    public Task<Game?> FindByBggIdAsync(int bggId, CancellationToken ct) => db.Games.FirstOrDefaultAsync(g => g.BggId == bggId, ct);

    public async Task<IReadOnlyList<Game>> GetManyAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
        await db.Games.Where(g => ids.Contains(g.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<Game>> SearchByNameAsync(string text, int take, CancellationToken ct) =>
        await db.Games.Where(g => g.Name.Contains(text)).OrderBy(g => g.Name).Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<Game>> GetStaleAsync(DateTimeOffset now, int take, CancellationToken ct)
    {
        var cutoff = now - Game.StaleAfter;
        var all = await db.Games.ToListAsync(ct);
        return all.Where(g => g.BggId != null && g.FetchedAt < cutoff).OrderBy(g => g.FetchedAt).Take(take).ToList();
    }

    public async Task<IReadOnlyList<Game>> GetByBggIdsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) =>
        await db.Games.Where(g => g.BggId != null && bggIds.Contains(g.BggId.Value)).ToListAsync(ct);

    public async Task<IReadOnlyList<Game>> GetNotOnBggAsync(CancellationToken ct) =>
        await db.Games.Where(g => g.BggId == null).ToListAsync(ct);

    public async Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct) =>
        await db.Games.AsNoTracking().ToListAsync(ct);

    public void Add(Game game) => db.Games.Add(game);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Members' BGG collections: one row per member with a BGG username, one entry per game owned or wanted.</summary>
public sealed class MemberCollectionRepository(GamesDbContext db) : IMemberCollectionRepository
{
    public Task<MemberCollection?> GetAsync(PersonId person, CancellationToken ct) =>
        db.MemberCollections.Include(c => c.Entries).FirstOrDefaultAsync(c => c.PersonId == person, ct);

    public async Task<IReadOnlyList<MemberCollection>> GetDueAsync(DateTimeOffset now, int take, CancellationToken ct)
    {
        // SQLite cannot order or compare DateTimeOffset in SQL; the table holds one row per linked member.
        var all = await db.MemberCollections.Include(c => c.Entries).ToListAsync(ct);
        return all.Where(c => c.IsDue(now)).OrderBy(c => c.DueAt).Take(take).ToList();
    }

    public async Task<IReadOnlyList<CollectionEntry>> GetEntriesAsync(CancellationToken ct) =>
        await db.CollectionEntries.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<CollectionEntry>> GetEntriesForAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) =>
        await db.CollectionEntries.AsNoTracking().Where(e => bggIds.Contains(e.BggId)).ToListAsync(ct);

    public async Task<IReadOnlyList<int>> GetMissingDetailsAsync(int take, CancellationToken ct) =>
        await db.CollectionEntries
            .Select(e => e.BggId).Distinct()
            .Where(id => !db.Games.Any(g => g.BggId == id))
            .OrderBy(id => id).Take(take).ToListAsync(ct);

    public void Add(MemberCollection collection) => db.MemberCollections.Add(collection);

    public void Remove(MemberCollection collection) => db.MemberCollections.Remove(collection);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Lease row in SQL so only one worker calls BGG at a time.</summary>
public sealed class SqlLease(GamesDbContext db, TimeProvider clock) : ILease
{
    private static readonly string Holder = $"{Environment.MachineName}:{Environment.ProcessId}";

    public async Task<bool> TryAcquireAsync(string name, TimeSpan duration, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var row = await db.Leases.FirstOrDefaultAsync(l => l.Name == name, ct);
        if (row is null)
        {
            db.Leases.Add(new LeaseRow { Name = name, Holder = Holder, ExpiresAt = now + duration });
        }
        else if (row.Holder == Holder || row.ExpiresAt < now)
        {
            row.Holder = Holder;
            row.ExpiresAt = now + duration;
        }
        else
        {
            return false;
        }

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }
}

public static class GamesModule
{
    public static IServiceCollection AddGamesModule(this IServiceCollection services)
    {
        services.AddScoped<IGameRepository, GameRepository>();
        services.AddScoped<IGameQueries, GameQueries>();
        services.AddScoped<IFindAGame, FindAGame>();
        services.AddScoped<IRecordGames, RecordGames>();
        services.AddScoped<IListClubGames, ListClubGames>();
        services.AddScoped<ILease, SqlLease>();
        services.AddScoped<RefreshGames>();
        services.AddScoped<IMemberCollectionRepository, MemberCollectionRepository>();
        services.AddScoped<ISyncMemberCollections, SyncMemberCollections>();
        services.AddScoped<IClubCollection, ClubCollection>();
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.BggUsernameChanged>, SyncOnBggUsernameChanged>();
        services.AddScoped<IMergeRecords<MemberCollection>>(sp => new MergeRecords<MemberCollection>(sp.GetRequiredService<GamesDbContext>()));
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.PeopleMerged>, MoveMergedCollections>();
        services.AddScoped<IDomainEventHandler<GameKnights.People.Contracts.NameClaimUndone>, UndoMergedCollections>();
        return services;
    }
}
