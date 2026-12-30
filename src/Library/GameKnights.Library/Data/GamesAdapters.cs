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
            // Gives a game's name without its row (want to play).
            e.HasIndex(g => new { g.BggId, g.Name });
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
            // Mechanisms and types are primitive collections (a JSON array in one column, as before), so the Collection's
            // filters query them in the database (board 21).
            e.PrimitiveCollection<List<string>>("_mechanisms")
                .HasColumnName("Mechanisms");
            e.Ignore(g => g.GameTypes);
            e.PrimitiveCollection<List<string>>("_gameTypes")
                .HasColumnName("GameTypes")
                .HasMaxLength(300);
            e.Property(g => g.Description).HasMaxLength(Game.DescriptionLength);
            e.Property(g => g.Weight).HasPrecision(4, 2);
            e.Property(g => g.BggRating).HasPrecision(4, 2);
            // The default is in the database too: the version before this one saves games without the column.
            e.Property(g => g.AddOn).HasDefaultValue(false);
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

public sealed class GameRepository(GamesDbContext db, RequestReads? reads = null) : IGameRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public IOutbox Outbox => db;

    public async Task<Game?> GetAsync(GameId id, CancellationToken ct) => await GetManyAsync([id], ct) is [var game] ? game : null;

    public Task<Game?> FindByBggIdAsync(int bggId, CancellationToken ct) => db.Games.FirstOrDefaultAsync(g => g.BggId == bggId, ct);

    public Task<IReadOnlyList<Game>> GetManyAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
        _reads.RowsAsync(this, ids, missing => db.Games.Where(g => missing.Contains(g.Id)).ToListAsync(ct), g => g.Id);

    public async Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
        await db.Games.Where(g => ids.Contains(g.Id)).Select(g => new { g.Id, g.Weight }).ToDictionaryAsync(g => g.Id, g => g.Weight, ct);

    public async Task<IReadOnlyDictionary<GameId, string>> GetNamesAsync(IReadOnlyCollection<GameId> ids, CancellationToken ct) =>
        ids.Count == 0
            ? new Dictionary<GameId, string>()
            : await db.Games.Where(g => EF.Parameter(ids.ToList()).Contains(g.Id)).Select(g => new { g.Id, g.Name }).ToDictionaryAsync(g => g.Id, g => g.Name, ct);

    public async Task<IReadOnlyList<GameDto>> SearchByNameAsync(string text, int take, CancellationToken ct) =>
        await WithoutExpansionList(await NamedAsync(text, take, ct)).ToListAsync(ct);

    public async Task<IReadOnlyList<int?>> GetBggIdsByNameAsync(string text, int take, CancellationToken ct) =>
        await (await NamedAsync(text, take, ct)).Select(g => g.BggId).ToListAsync(ct);

    /// <summary>The first games by name whose name holds the text, in any letter case, expansions and accessories left out.</summary>
    private async Task<IQueryable<Game>> NamedAsync(string text, int take, CancellationToken ct)
    {
        // SQLite's LIKE ignores letter case for A to Z only: any other letter matches anything there, and is compared here.
        // Split only where there is one: with no separators given, Split would split at spaces.
        char[] others = [.. text.Where(c => !char.IsAscii(c))];
        var pattern = string.Join('%', (others.Length == 0 ? [text] : text.Split(others)).Select(MemberCollectionRepository.Escaped).Prepend("").Append(""));
        var named = db.Games.Where(g => !g.AddOn && EF.Functions.Like(g.Name, pattern, "\\"));
        if (others.Length == 0)
        {
            return named.OrderBy(g => g.Name).Take(take);
        }

        var ids = (await named.OrderBy(g => g.Name).Select(g => new { g.Id, g.Name }).ToListAsync(ct))
            .Where(g => g.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).Take(take).Select(g => g.Id).ToList();
        return db.Games.Where(g => ids.Contains(g.Id)).OrderBy(g => g.Name);
    }

    public async Task<IReadOnlyList<GameDto>> GetWithoutExpansionListAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
    {
        var ids = bggIds.ToArray();
        return await WithoutExpansionList(db.Games.Where(g => g.BggId != null && ids.Contains(g.BggId.Value))).ToListAsync(ct);
    }

    public async Task<bool?> FindAddOnMarkAsync(int bggId, CancellationToken ct) =>
        await db.Games.Where(g => g.BggId == bggId).Select(g => (bool?)g.AddOn).FirstOrDefaultAsync(ct);

    public async Task<(string Name, int MaxPlayers)?> FindNameAndMaxPlayersAsync(int bggId, CancellationToken ct) =>
        await db.Games.Where(g => g.BggId == bggId).Select(g => new { g.Name, g.MaxPlayers }).FirstOrDefaultAsync(ct) is { } saved
            ? (saved.Name, saved.MaxPlayers)
            : null;

    /// <summary>A game as a search answers it: its list of expansions, long for some games, is not read.</summary>
    private static IQueryable<GameDto> WithoutExpansionList(IQueryable<Game> games) =>
        games.Select(g => new GameDto(
            g.Id, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating, null,
            EF.Property<List<string>>(g, "_mechanisms"), g.Description, g.Link, g.AddedBy, g.TutorialLink, EF.Property<List<string>>(g, "_gameTypes"), g.AddOn));

    public async Task MarkAddOnsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
    {
        // BGG can list thousands: one parameter holds them all. Most searches find none to mark, and then nothing is written.
        var ids = bggIds.ToArray();
        var unmarked = ids.Length == 0 ? [] : await db.Games
            .Where(g => g.BggId != null && !g.AddOn && EF.Parameter(ids).Contains(g.BggId.Value)).Select(g => g.Id).ToListAsync(ct);
        if (unmarked.Count > 0)
        {
            await db.Games.Where(g => unmarked.Contains(g.Id)).ExecuteUpdateAsync(s => s.SetProperty(g => g.AddOn, true), ct);
        }
    }

    public async Task<IReadOnlyList<int>> GetNotLoadedAsync(int afterBggId, int take, CancellationToken ct) =>
        await db.Games.Where(g => g.BggId > afterBggId && g.BggAnsweredAt == null).OrderBy(g => g.BggId).Take(take).Select(g => g.BggId!.Value).ToListAsync(ct);

    public async Task<IReadOnlyList<Game>> GetByBggIdsAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) =>
        await db.Games.Where(g => g.BggId != null && bggIds.Contains(g.BggId.Value)).ToListAsync(ct);

    public async Task<IReadOnlyList<Game>> GetNotOnBggAsync(CancellationToken ct) =>
        await db.Games.Where(g => g.BggId == null).ToListAsync(ct);

    public async Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct) =>
        await db.Games.AsNoTracking().ToListAsync(ct);

    public Task<int> CountGamesAsync(CancellationToken ct) =>
        db.Games.Where(g => g.BggId != null).Select(g => g.BggId).Distinct().CountAsync(ct);

    public void Add(Game game) => db.Games.Add(game);

    public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => db.InTurnAsync(change, ct);

    public Task SaveAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

/// <summary>Members' BGG collections: one row per member with a BGG username, one entry per game owned or wanted.</summary>
public sealed class MemberCollectionRepository(GamesDbContext db, RequestReads? reads = null) : IMemberCollectionRepository
{
    private readonly RequestReads _reads = reads ?? new();

    public Task<MemberCollection?> GetAsync(PersonId person, CancellationToken ct) =>
        _reads.OnceAsync(this, person, () => db.MemberCollections.Include(c => c.Entries).FirstOrDefaultAsync(c => c.PersonId == person, ct));

    public async Task<CollectionSyncDto?> GetStatusAsync(PersonId person, CancellationToken ct) =>
        await db.MemberCollections.AsNoTracking().Where(c => c.PersonId == person)
            .Select(c => new { c.BggUsername, c.State, c.LastSyncedAt, c.Problem }).FirstOrDefaultAsync(ct) is { } c
            ? new CollectionSyncDto(c.BggUsername, c.State.ToString(), c.LastSyncedAt, c.Problem)
            : null;

    public async Task<IReadOnlyList<string>> GetWantedNamesAsync(PersonId person, CancellationToken ct) =>
        await db.CollectionEntries.Where(e => e.PersonId == person && e.WantToPlay).Select(e => e.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<MemberCollection>> GetDueAsync(DateTimeOffset now, int take, CancellationToken ct)
    {
        // SQLite cannot order or compare DateTimeOffset in SQL, so the times are read first, one small row for each linked
        // member, and only the collections due come with their games.
        var due = (await db.MemberCollections.Select(c => new { c.PersonId, c.DueAt }).ToListAsync(ct))
            .Where(c => c.DueAt <= now).OrderBy(c => c.DueAt).Take(take).Select(c => c.PersonId).ToList();
        return due.Count == 0
            ? []
            : (await db.MemberCollections.Include(c => c.Entries).Where(c => EF.Parameter(due).Contains(c.PersonId)).ToListAsync(ct))
                .Where(c => c.IsDue(now)).OrderBy(c => c.DueAt).ToList();
    }

    public async Task<IReadOnlyList<CollectionEntry>> GetEntriesAsync(CancellationToken ct) =>
        await db.CollectionEntries.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<(PersonId Person, DateTimeOffset? LastSyncedAt)>> GetLinkedAsync(CancellationToken ct) =>
        [.. (await db.MemberCollections.AsNoTracking().Select(c => new { c.PersonId, c.LastSyncedAt }).ToListAsync(ct)).Select(c => (c.PersonId, c.LastSyncedAt))];

    public async Task<IReadOnlyList<CollectionEntry>> GetEntriesForAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) =>
        await db.CollectionEntries.AsNoTracking().Where(e => bggIds.Contains(e.BggId)).ToListAsync(ct);

    public async Task<IReadOnlyList<int>> GetMissingDetailsAsync(IReadOnlyCollection<int> except, int take, CancellationToken ct)
    {
        var leftOut = except.ToArray();
        return await db.CollectionEntries
            .Select(e => e.BggId).Distinct()
            .Where(id => !EF.Parameter(leftOut).Contains(id) && !db.Games.Any(g => g.BggId == id))
            .OrderBy(id => id).Take(take).ToListAsync(ct);
    }

    /// <summary>
    /// The Collection's page in SQL (board 21): owned BGG games (one row per BGG id, its saved game if any) and games not
    /// on BGG, filtered, ordered and paged. How many there are in all is counted from the lists, with no game read.
    /// </summary>
    public async Task<CollectionSlice> FindAsync(CollectionSearch q, CancellationToken ct)
    {
        var owned = db.CollectionEntries.Where(e => e.Owned);
        var rows = Matching(q);
        // Most wanted: members wanting to play it, most first; by host: its first owner (or whoever added it) in the
        // order given, everyone by name; then by name, case ignored (SQLite compares in binary unless told; SQL
        // Server's collation already ignores case).
        var wanting = db.CollectionEntries.Where(e => e.WantToPlay);
        IOrderedQueryable<CollectionRow> ordered = q.Sort switch
        {
            GameSorts.MostWanted => rows.OrderByDescending(r => wanting.Count(e => (int?)e.BggId == r.BggId)),
            GameSorts.ByHost => rows.OrderBy(HostRank(q.HostOrder ?? [], owned)),
            _ => rows.OrderBy(r => 0),
        };
        ordered = ordered.ThenBy(r => EF.Functions.Collate(r.Name, "NOCASE"));
        var page = await ordered.ThenBy(r => r.BggId).Skip(q.Skip).Take(q.Take)
            .Select(r => new { r.BggId, r.GameId }).ToListAsync(ct);

        var total = await owned.Select(e => (int?)e.BggId).Distinct()
            .Concat(db.Games.Where(g => g.BggId == null).Select(g => g.BggId)).CountAsync(ct);
        // A page with room left is the last one, so it says how many match by itself.
        var last = page.Count < q.Take && (page.Count > 0 || q.Skip == 0);
        var matching = !q.Filters ? total : last ? q.Skip + page.Count : await CountMatchingAsync(q, ct);
        return new CollectionSlice([.. page.Select(p => new CollectionKey(p.BggId, p.BggId is null ? p.GameId : null))], total, matching);
    }

    public Task<int> CountMatchingAsync(CollectionSearch q, CancellationToken ct) => Matching(q).CountAsync(ct);

    public async Task<IReadOnlyList<string>> GetCollectionMechanismsAsync(CancellationToken ct)
    {
        // Only that one column of the collection's games is read (SQLite has no APPLY to flatten it).
        var mechanisms = await db.Games
            .Where(g => g.BggId == null || db.CollectionEntries.Any(e => e.Owned && (int?)e.BggId == g.BggId))
            .Select(g => EF.Property<List<string>>(g, "_mechanisms"))
            .ToListAsync(ct);
        return [.. mechanisms.SelectMany(m => m).Distinct().Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Games' names by BGG id. Each id has one game, but grouped by it SQLite reads the names from the index on BGG id and
    /// name; joined to the games themselves it picks the index on BGG id alone and reads every game's row.</summary>
    private IQueryable<NameByBggId> Names() =>
        db.Games.Where(g => g.BggId != null).GroupBy(g => g.BggId).Select(g => new NameByBggId { BggId = g.Key, Name = g.Min(x => x.Name) });

    /// <summary>
    /// The games of the collection these filters leave. A game's own row is read only for a filter or an order that needs
    /// more of it than its name.
    /// </summary>
    private IQueryable<CollectionRow> Matching(CollectionSearch q)
    {
        var owned = db.CollectionEntries.Where(e => e.Owned);
        var lists = owned.GroupBy(e => e.BggId).Select(g => new { BggId = g.Key, Name = g.Min(e => e.Name)! });
        var bgg = q.NeedsDetails
            ? from l in lists
              join g in db.Games on (int?)l.BggId equals g.BggId into cached
              from g in cached.DefaultIfEmpty()
              select new CollectionRow
              {
                  BggId = l.BggId,
                  GameId = (GameId?)g!.Id,
                  Name = g == null ? l.Name : g.Name,
                  Weight = g == null ? 0m : g.Weight,
                  AddedBy = g!.AddedBy,
              }
            : from l in lists
              join n in Names() on (int?)l.BggId equals n.BggId into cached
              from n in cached.DefaultIfEmpty()
              // EF unions a null only when it comes from a column of its type, so both are taken from no game at all.
              select new CollectionRow
              {
                  BggId = l.BggId,
                  GameId = db.Games.Where(_ => false).Select(g => (GameId?)g.Id).FirstOrDefault(),
                  Name = n!.Name ?? l.Name,
                  Weight = 0m,
                  AddedBy = db.Games.Where(_ => false).Select(g => g.AddedBy).FirstOrDefault(),
              };
        var notOnBgg = db.Games.Where(g => g.BggId == null).Select(g => new CollectionRow
        {
            BggId = g.BggId,
            GameId = g.Id,
            Name = g.Name,
            Weight = g.Weight,
            AddedBy = g.AddedBy,
        });
        var rows = bgg.Concat(notOnBgg);
        if (q.MatchesNothing)
        {
            rows = rows.Where(_ => false);
        }

        if (q.Name is { } name)
        {
            var pattern = Holding(name);
            rows = rows.Where(r => EF.Functions.Like(r.Name, pattern, "\\"));
        }

        // Within each filter a row matches any value chosen (OR'd in SQL); across filters, every one.
        if (q.Weights.Count > 0)
        {
            rows = rows.Where(AnyOf(q.Weights, w =>
            {
                var (over, from, below, atMost) = (w.Over, w.From, w.Below, w.AtMost);
                return r => (over == null || r.Weight > over) && (from == null || r.Weight >= from)
                    && (below == null || r.Weight < below) && (atMost == null || r.Weight <= atMost);
            }));
        }

        if (q.Owners.Count > 0)
        {
            rows = rows.Where(AnyOf(q.Owners, owner =>
                r => r.AddedBy == owner || owned.Any(e => e.PersonId == owner && (int?)e.BggId == r.BggId)));
        }

        if (q.Mechanisms.Count > 0)
        {
            rows = rows.Where(AnyOf(q.Mechanisms, mechanism =>
                r => db.Games.Any(g => g.Id == r.GameId && EF.Property<List<string>>(g, "_mechanisms").Contains(mechanism))));
        }

        // Game list filters (FR-312-2): a game for at least this many players, and no longer than this many minutes; a
        // game with no details (not saved yet) matches neither.
        if (q.Players is { } players)
        {
            rows = rows.Where(r => db.Games.Any(g => g.Id == r.GameId && g.MaxPlayers >= players));
        }

        if (q.MaxMinutes is { } minutes)
        {
            rows = rows.Where(r => db.Games.Any(g => g.Id == r.GameId && g.PlayingTimeMinutes <= minutes));
        }

        if (q.Types.Count > 0 || q.Unclassified)
        {
            var types = q.Types.ToList();
            var unclassified = q.Unclassified;
            rows = rows.Where(r =>
                (unclassified && (r.GameId == null || db.Games.Any(g => g.Id == r.GameId && !EF.Property<List<string>>(g, "_gameTypes").Any())))
                || db.Games.Any(g => g.Id == r.GameId && EF.Property<List<string>>(g, "_gameTypes").Any(t => types.Contains(t))));
        }

        return rows;
    }

    public async Task<WantToPlaySlice> FindWantedAsync(string? name, int skip, int take, CancellationToken ct)
    {
        // Who wants each game is counted once, in one grouped read; a game with no details yet takes its name from the lists.
        var rows =
            from w in db.CollectionEntries.Where(e => e.WantToPlay).GroupBy(e => e.BggId)
                .Select(w => new { BggId = w.Key, Wanted = w.Count(), Name = w.Min(e => e.Name)! })
            join n in Names() on (int?)w.BggId equals n.BggId into cached
            from n in cached.DefaultIfEmpty()
            select new { w.BggId, w.Wanted, Name = n!.Name ?? w.Name };
        if (name is not null)
        {
            var pattern = Holding(name);
            rows = rows.Where(r => EF.Functions.Like(r.Name, pattern, "\\"));
        }

        var page = await rows
            .OrderByDescending(r => r.Wanted)
            .ThenBy(r => EF.Functions.Collate(r.Name, "NOCASE")).ThenBy(r => r.BggId)
            .Skip(skip).Take(take).Select(r => r.BggId).ToListAsync(ct);
        return new WantToPlaySlice(page, await rows.CountAsync(ct));
    }

    /// <summary>The LIKE pattern for a name holding this text, its own wildcards taken as written.</summary>
    private static string Holding(string text) => "%" + Escaped(text) + "%";

    internal static string Escaped(string text) => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public async Task<IReadOnlyList<PersonId>> GetCollectionOwnersAsync(CancellationToken ct)
    {
        var owners = await db.CollectionEntries.Where(e => e.Owned).Select(e => e.PersonId).Distinct().ToListAsync(ct);
        var adders = await db.Games.Where(g => g.BggId == null && g.AddedBy != null).Select(g => g.AddedBy!.Value).Distinct().ToListAsync(ct);
        return [.. owners.Concat(adders).Distinct()];
    }

    /// <summary>
    /// A row's place in the host order, as SQL: the lowest place among its owners (or of whoever added a game not on
    /// BGG); a game nobody in the order owns goes last. The order is written into the query as a CASE over the people.
    /// </summary>
    private static System.Linq.Expressions.Expression<Func<CollectionRow, int>> HostRank(IReadOnlyList<PersonId> order, IQueryable<CollectionEntry> owned)
    {
        System.Linq.Expressions.Expression<Func<CollectionRow, int>> template = r =>
            r.AddedBy != null ? Place(r.AddedBy.Value) : owned.Where(e => (int?)e.BggId == r.BggId).Min(e => (int?)Place(e.PersonId)) ?? int.MaxValue;
        return (System.Linq.Expressions.Expression<Func<CollectionRow, int>>)new PlaceInliner(order).Visit(template);
    }

    /// <summary>One condition per value, OR'd into a single predicate SQL can run.</summary>
    private static System.Linq.Expressions.Expression<Func<CollectionRow, bool>> AnyOf<T>(
        IEnumerable<T> values, Func<T, System.Linq.Expressions.Expression<Func<CollectionRow, bool>>> each)
    {
        var row = System.Linq.Expressions.Expression.Parameter(typeof(CollectionRow), "r");
        System.Linq.Expressions.Expression? body = null;
        foreach (var value in values)
        {
            var one = each(value);
            var rebound = new RowRebinder(one.Parameters[0], row).Visit(one.Body);
            body = body is null ? rebound : System.Linq.Expressions.Expression.OrElse(body, rebound);
        }

        return System.Linq.Expressions.Expression.Lambda<Func<CollectionRow, bool>>(body ?? System.Linq.Expressions.Expression.Constant(true), row);
    }

    private sealed class RowRebinder(System.Linq.Expressions.ParameterExpression from, System.Linq.Expressions.ParameterExpression to) : System.Linq.Expressions.ExpressionVisitor
    {
        protected override System.Linq.Expressions.Expression VisitParameter(System.Linq.Expressions.ParameterExpression node) => node == from ? to : node;
    }

    /// <summary>Stands in for the CASE <see cref="PlaceInliner"/> writes; never called.</summary>
    private static int Place(PersonId person) => throw new InvalidOperationException("Inlined into SQL.");

    private sealed class PlaceInliner(IReadOnlyList<PersonId> order) : System.Linq.Expressions.ExpressionVisitor
    {
        protected override System.Linq.Expressions.Expression VisitMethodCall(System.Linq.Expressions.MethodCallExpression node)
        {
            if (node.Method.Name != nameof(Place) || node.Method.DeclaringType != typeof(MemberCollectionRepository))
            {
                return base.VisitMethodCall(node);
            }

            var person = Visit(node.Arguments[0]);
            System.Linq.Expressions.Expression place = System.Linq.Expressions.Expression.Constant(int.MaxValue);
            for (var i = order.Count - 1; i >= 0; i--)
            {
                place = System.Linq.Expressions.Expression.Condition(
                    System.Linq.Expressions.Expression.Equal(person, System.Linq.Expressions.Expression.Constant(order[i], typeof(PersonId))),
                    System.Linq.Expressions.Expression.Constant(i), place);
            }

            return place;
        }
    }

    private sealed class NameByBggId
    {
        public int? BggId { get; init; }
        public string? Name { get; init; }
    }

    /// <summary>One row of the Collection as SQL sees it, before its details are read.</summary>
    private sealed class CollectionRow
    {
        public int? BggId { get; init; }
        public GameId? GameId { get; init; }
        public string Name { get; init; } = "";
        public decimal Weight { get; init; }
        public PersonId? AddedBy { get; init; }
    }

    public void Add(MemberCollection collection) => db.MemberCollections.Add(collection);

    public void Remove(MemberCollection collection) => db.MemberCollections.Remove(collection);

    public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => db.InTurnAsync(change, ct);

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
        services.AddScoped<ILoadImportedGames, LoadImportedGames>();
        services.AddSingleton<IRememberedBggSearches, MemoryRememberedBggSearches>();
        services.AddSingleton<IGameLoadingProgress, MemoryGameLoadingProgress>();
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
