using System.Xml.Linq;
using GameKnights.Games.Reference.Bgg;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// Members' BGG collections (T236, T240): stored and read back through the migrated SQLite database, a re-read merged
/// in place, and BGG's collection answer read into owned and want-to-play games without expansions. Games are from
/// tests/assets/senario-democracy-01.json.
/// </summary>
public sealed class MemberCollectionStorageTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"games-{Guid.NewGuid():N}.db");

    private GamesDbContext NewContext() => new(new DbContextOptionsBuilder<GamesDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("games___Migrations"))
        .Options);

    [Fact]
    public async Task A_collection_is_stored_merged_and_dropped_through_the_migrated_database()
    {
        var ct = TestContext.Current.CancellationToken;
        var bella = PersonId.New();
        var now = DateTimeOffset.UtcNow;
        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync(ct);
            var store = new MemberCollectionRepository(db);
            var mine = MemberCollection.Start(bella, "bella", now);
            mine.Merge([new CollectionItem(5, "Acquire", true, false), new CollectionItem(13, "Catan", false, true)], now);
            store.Add(mine);
            await store.SaveAsync(ct);
        }

        await using (var db = NewContext())
        {
            var store = new MemberCollectionRepository(db);
            var mine = (await store.GetAsync(bella, ct))!;
            Assert.Equal(("bella", CollectionSyncState.Synced, 2), (mine.BggUsername, mine.State, mine.Entries.Count));
            Assert.Equal([13], (await store.GetEntriesForAsync([13], ct)).Where(e => e.WantToPlay).Select(e => e.BggId));
            Assert.Equal([5, 13], await store.GetMissingDetailsAsync(10, ct));
            Assert.Empty(await store.GetDueAsync(now, 10, ct));

            // Re-read: Acquire kept, Catan gone, Bohnanza new.
            mine.Merge([new CollectionItem(5, "Acquire", true, true), new CollectionItem(11, "Bohnanza", true, false)], now);
            await store.SaveAsync(ct);
        }

        await using (var db = NewContext())
        {
            var store = new MemberCollectionRepository(db);
            Assert.Equal([5, 11], (await store.GetEntriesAsync(ct)).Select(e => e.BggId).Order());
            store.Remove((await store.GetAsync(bella, ct))!);
            await store.SaveAsync(ct);
        }

        await using (var db = NewContext())
        {
            Assert.Empty(await new MemberCollectionRepository(db).GetEntriesAsync(ct));
        }
    }

    [Fact]
    public void BGGs_collection_answer_is_read_into_owned_and_wanted_games_without_expansions()
    {
        var xml = XDocument.Parse("""
            <items totalitems="3">
              <item objecttype="thing" objectid="5" subtype="boardgame"><name sortindex="1">Acquire</name><status own="1" wanttoplay="0" /></item>
              <item objecttype="thing" objectid="13" subtype="boardgame"><name sortindex="1">Catan</name><status own="0" wanttoplay="1" /></item>
              <item objecttype="thing" objectid="926" subtype="boardgameexpansion"><name sortindex="1">Catan: Cities &amp; Knights</name><status own="1" /></item>
            </items>
            """);

        Assert.Equal(
            [new CollectionItem(5, "Acquire", true, false), new CollectionItem(13, "Catan", false, true)],
            BggGameReference.ParseCollection(xml));
        Assert.Null(BggGameReference.ParseCollection(XDocument.Parse("<errors><error><message>Invalid username specified</message></error></errors>")));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }
}
