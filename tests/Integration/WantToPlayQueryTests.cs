using System.Diagnostics;
using System.Text.RegularExpressions;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #45: want to play counts who wants each game in one grouped read and takes the names from an index, and gives the
/// same games in the same order as reading every wanted game did.
/// </summary>
public sealed class WantToPlayQueryTests : IDisposable
{
    private const string Index = "IX_games_Game_BggId_Name";
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"wanted-{Guid.NewGuid():N}.db");
    private readonly CommandLog _log = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private GamesDbContext NewContext() => new(new DbContextOptionsBuilder<GamesDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("games___Migrations"))
        .AddInterceptors(_log)
        .Options);

    /// <summary>
    /// The size-test collection for three members who want different games of it. One names some games differently, and
    /// every seventh game has no details yet.
    /// </summary>
    internal static async Task SeedAsync(GamesDbContext db)
    {
        var now = DateTimeOffset.UtcNow;
        var items = LargeCollection.Items();
        db.Games.AddRange(items.Where(i => i.BggId % 7 != 0).Select(i => Game.FromReference(LargeCollection.Details(i.BggId), now)));
        db.Games.Add(Game.NotOnBgg(new OwnGameInput("Club-made game", 3, 6, 40), PersonId.New(), now));
        IReadOnlyList<CollectionItem>[] lists =
        [
            items,
            [.. items.Where(i => i.BggId % 2 == 0).Select(i => i with { Name = $"another name {i.BggId % 50}", Owned = false, WantToPlay = true })],
            [.. items.Where(i => i.BggId % 3 == 0).Select(i => i with { Name = $"Zed {i.BggId}", WantToPlay = i.BggId % 4 == 0 })],
        ];
        foreach (var (list, n) in lists.Select((l, n) => (l, n)))
        {
            var member = MemberCollection.Start(PersonId.New(), $"member{n}", now);
            member.Merge([.. list], now);
            db.MemberCollections.Add(member);
        }

        await db.SaveChangesAsync(Ct);
    }

    /// <summary>The order as it was worked out before: every wanted game's whole row, its members counted for each.</summary>
    private static async Task<List<int>> AsBeforeAsync(GamesDbContext db, string? name)
    {
        var wanting = db.CollectionEntries.Where(e => e.WantToPlay);
        var rows =
            from id in wanting.Select(e => e.BggId).Distinct()
            join g in db.Games on (int?)id equals g.BggId into cached
            from g in cached.DefaultIfEmpty()
            select new { BggId = id, Name = g == null ? wanting.Where(e => e.BggId == id).Min(e => e.Name)! : g.Name };
        if (name is not null)
        {
            rows = rows.Where(r => EF.Functions.Like(r.Name, $"%{name}%"));
        }

        return await rows
            .OrderByDescending(r => wanting.Count(e => e.BggId == r.BggId))
            .ThenBy(r => EF.Functions.Collate(r.Name, "NOCASE")).ThenBy(r => r.BggId)
            .Select(r => r.BggId).ToListAsync(Ct);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("game 01")]
    [InlineData("ANOTHER")]
    [InlineData("nothing is called this")]
    public async Task The_same_games_come_in_the_same_order_as_before(string? name)
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync(Ct);
        await SeedAsync(db);
        var before = await AsBeforeAsync(db, name);

        var games = new MemberCollectionRepository(db);
        var whole = await games.FindWantedAsync(name, 0, int.MaxValue, Ct);
        var second = await games.FindWantedAsync(name, 24, 24, Ct);

        Assert.Equal(before, whole.Page);
        Assert.Equal(before.Count, whole.Total);
        Assert.Equal(before.Skip(24).Take(24), second.Page);
        Assert.Equal(before.Count, second.Total);
    }

    [Fact]
    public async Task The_names_come_from_the_index_without_reading_a_games_row()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync(Ct);
        await SeedAsync(db);

        _log.Recording = true;
        await new MemberCollectionRepository(db).FindWantedAsync(null, 0, 24, Ct);
        _log.Recording = false;

        var plan = await CommandLog.PlanAsync(db, _log.Queries[0], Ct);
        Assert.Contains(plan, l => l.Contains($"USING COVERING INDEX {Index}", StringComparison.Ordinal));
    }

    /// <summary>The Collection too: a page, its total and a search by name read BGG games' names from the index alone.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("game 01")]
    public async Task The_collection_by_name_reads_no_BGG_games_row(string? name)
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync(Ct);
        await SeedAsync(db);

        _log.Recording = true;
        await new MemberCollectionRepository(db).FindAsync(ClubCollection.Query(new CollectionFilter(Name: name), 0, 24), Ct);
        _log.Recording = false;

        Assert.Equal(name is null ? 2 : 3, _log.Queries.Count);
        for (var i = 0; i < _log.Queries.Count; i++)
        {
            var query = _log.Queries[i];
            var plan = await CommandLog.PlanAsync(db, query, Ct);
            // A plan names each read of the games by its alias. Only games not on BGG, found by their missing BGG id, are read in full.
            foreach (var alias in Regex.Matches(query.Sql, "\"games_Game\" AS \"(\\w+)\"").Select(m => m.Groups[1].Value))
            {
                var read = Assert.Single(plan, l => l.StartsWith($"SCAN {alias} ", StringComparison.Ordinal) || l == $"SCAN {alias}" || l.StartsWith($"SEARCH {alias} ", StringComparison.Ordinal));
                Assert.True(read.Contains(" COVERING ", StringComparison.Ordinal) || read.EndsWith("(BggId=?)", StringComparison.Ordinal), read);
            }

            Assert.Equal(i != 1, plan.Any(l => l.Contains($"USING COVERING INDEX {Index}", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public async Task Adding_the_index_changes_no_record_and_keeps_one_game_for_each_BGG_id()
    {
        await using var db = NewContext();
        var migrator = db.GetService<IMigrator>();
        var adds = db.Database.GetMigrations().Single(m => m.EndsWith("_GameNameIndex", StringComparison.Ordinal));
        // A database with every other migration, later ones too: today's code writes columns that came after the index.
        await migrator.MigrateAsync(null, Ct);
        await db.Database.ExecuteSqlRawAsync("DROP INDEX \"IX_games_Game_BggId_Name\"", Ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM \"games___Migrations\" WHERE \"MigrationId\" = {0}", [adds], Ct);
        await SeedAsync(db);
        var before = await RowsAsync(db);
        Assert.Equal([adds], await db.Database.GetPendingMigrationsAsync(Ct));

        var clock = Stopwatch.StartNew();
        await migrator.MigrateAsync(null, Ct);
        TestContext.Current.TestOutputHelper!.WriteLine($"{before.Count} rows, index added in {clock.ElapsedMilliseconds} ms");

        Assert.Equal(before, await RowsAsync(db));
        db.ChangeTracker.Clear();
        db.Games.Add(Game.FromReference(LargeCollection.Details(1), DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
    }

    /// <summary>Every row of every table of the module but its list of migrations, as text.</summary>
    private static async Task<List<string>> RowsAsync(GamesDbContext db)
    {
        await db.Database.OpenConnectionAsync(Ct);
        var tables = await ReadAsync("SELECT name FROM sqlite_master WHERE type = 'table' AND name <> 'games___Migrations' ORDER BY name");
        List<string> rows = [];
        foreach (var table in tables)
        {
            rows.AddRange((await ReadAsync($"SELECT * FROM \"{table}\"")).Select(r => $"{table}|{r}"));
        }

        return rows;

        async Task<List<string>> ReadAsync(string sql)
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = sql;
            await using var reader = await command.ExecuteReaderAsync(Ct);
            List<string> read = [];
            while (await reader.ReadAsync(Ct))
            {
                read.Add(string.Join("|", Enumerable.Range(0, reader.FieldCount).Select(reader.GetValue)));
            }

            return read;
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
