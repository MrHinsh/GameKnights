using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// T248: a game's types are stored with it through the migrated SQLite database, replaced by a refresh, and set by
/// the host of a game not on BGG; a game with none reads back with none (Unclassified).
/// </summary>
public sealed class GameTypeStorageTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"games-{Guid.NewGuid():N}.db");

    private GamesDbContext NewContext() => new(new DbContextOptionsBuilder<GamesDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("games___Migrations"))
        .Options);

    private static GameReferenceData Azul(params string[] types) => new(230802, "Azul", null, 2, 4, 2, 45, 1.76m, 7.8m, GameTypes: types);

    [Fact]
    public async Task Game_types_are_stored_replaced_on_refresh_and_set_for_a_game_not_on_BGG()
    {
        var ct = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.UtcNow;
        GameId azul, own, hamlet;
        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync(ct);
            var store = new GameRepository(db);
            var a = Game.FromReference(Azul(GameTypes.Abstract, GameTypes.Family), now);
            var h = Game.FromReference(new GameReferenceData(276086, "Hamlet", null, 1, 4, 3, 100, 2.95m, 6.8m), now);
            var o = Game.NotOnBgg(new OwnGameInput("Club-made game", 3, 6, 40, GameTypes: [GameTypes.Party]), PersonId.New(), now);
            store.Add(a);
            store.Add(h);
            store.Add(o);
            await store.SaveAsync(ct);
            (azul, hamlet, own) = (a.Id, h.Id, o.Id);
        }

        await using (var db = NewContext())
        {
            var store = new GameRepository(db);
            Assert.Equal([GameTypes.Family, GameTypes.Abstract], (await store.GetAsync(azul, ct))!.GameTypes);
            Assert.Empty((await store.GetAsync(hamlet, ct))!.GameTypes);
            Assert.Equal([GameTypes.Party], (await store.GetAsync(own, ct))!.GameTypes);

            (await store.GetAsync(azul, ct))!.Update(Azul(GameTypes.Abstract), now);
            var o = (await store.GetAsync(own, ct))!;
            o.Describe(new OwnGameInput(o.Name, 3, 6, 40, GameTypes: [GameTypes.Party, GameTypes.Family]), now);
            await store.SaveAsync(ct);
        }

        await using (var db = NewContext())
        {
            var store = new GameRepository(db);
            Assert.Equal([GameTypes.Abstract], (await store.GetAsync(azul, ct))!.GameTypes);
            Assert.Equal([GameTypes.Family, GameTypes.Party], (await store.GetAsync(own, ct))!.GameTypes);
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
