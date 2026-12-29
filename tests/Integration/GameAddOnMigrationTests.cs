using GameKnights.Host.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GameKnights.Tests.Integration;

/// <summary>Saved games gain two columns and nothing else changes, so the version of the site before them still runs on the database.</summary>
public sealed class GameAddOnMigrationTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>How the version before saves a game: it names neither new column.</summary>
    private const string InsertBefore =
        "INSERT INTO games_Game (Id, BggId, Name, MinPlayers, MaxPlayers, PlayingTimeMinutes, Weight, BggRating, FetchedAt, Expansions, Mechanisms, GameTypes) VALUES ({0}, {1}, {2}, 2, 4, 45, '2.10', '7.50', '2026-12-01 18:00:00+00:00', '[]', '[]', '[]')";

    private static Task<int> SaveAsBeforeAsync(DbContext db, int bggId, string name) =>
        db.Database.ExecuteSqlRawAsync(InsertBefore, [Guid.NewGuid().ToString().ToUpperInvariant(), bggId, name], Ct);

    /// <summary>Every table and index, with how it is made, but for the games' own table.</summary>
    private static Task<List<string>> SchemaAsync(DbContext db) =>
        db.Database.SqlQueryRaw<string>("SELECT type || ' ' || name || ' ' || CASE WHEN name = 'games_Game' THEN '' ELSE COALESCE(sql, '') END AS Value FROM sqlite_master").ToListAsync(Ct);

    private static Task<List<string>> ColumnsAsync(DbContext db) =>
        db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('games_Game')").ToListAsync(Ct);

    [Fact]
    public async Task Saved_games_are_unmarked_and_not_yet_answered_for_and_everything_else_stays()
    {
        await using var store = GameStore.Empty();
        List<string> schema, columns;
        await using (var old = store.NewContext())
        {
            var before = old.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_GameAddOnAndLoadedOnce", StringComparison.Ordinal)).Last();
            await old.GetService<IMigrator>().MigrateAsync(before, Ct);
            for (var i = 1; i <= 50; i++)
            {
                await SaveAsBeforeAsync(old, i, $"Game {i}");
            }

            schema = await SchemaAsync(old);
            columns = await ColumnsAsync(old);
        }

        await using (var db = store.NewContext())
        {
            await Database.PrepareAsync(db, Ct);
        }

        await using var after = store.NewContext();
        var games = await after.Games.AsNoTracking().ToListAsync(Ct);
        Assert.Equal(50, games.Count);
        Assert.All(games, g => Assert.Equal((false, null, 2.1m, new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero)), (g.AddOn, g.BggAnsweredAt, g.Weight, g.FetchedAt)));
        Assert.Equal(schema.Order(), (await SchemaAsync(after)).Order());
        Assert.Equal(["AddOn", "BggAnsweredAt"], (await ColumnsAsync(after)).Except(columns).Order());
        Assert.Empty(columns.Except(await ColumnsAsync(after)));

        // The version before, still running while the site is swapped, saves a game on the changed database.
        await SaveAsBeforeAsync(after, 51, "Saved by the version before");
        var saved = await after.Games.AsNoTracking().SingleAsync(g => g.BggId == 51, Ct);
        Assert.Equal((false, null), (saved.AddOn, saved.BggAnsweredAt));
    }
}
