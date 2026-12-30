using System.Xml.Linq;
using GameKnights.Games.Reference.Bgg;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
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
            Assert.Equal([5, 13], await store.GetMissingDetailsAsync([], 10, ct));
            Assert.Equal([13], await store.GetMissingDetailsAsync([5], 1, ct)); // left out before the limit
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

    /// <summary>What a member does while BGG is being read, from another connection to the same database as their own request is.</summary>
    [Theory]
    [InlineData("new username", "new-name", CollectionSyncState.Queued, "")]
    [InlineData("no username", null, null, "")]
    [InlineData("read again", "old-name", CollectionSyncState.Queued, "5")]
    [InlineData("nothing", "old-name", CollectionSyncState.Synced, "5")]
    public async Task What_a_member_changes_while_BGG_is_read_is_kept(string meanwhile, string? username, CollectionSyncState? state, string games)
    {
        var ct = TestContext.Current.CancellationToken;
        var daisy = PersonId.New();
        var nothing = new WhileReading(() => Task.CompletedTask);
        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync(ct);
            await Sync(db, nothing).UsernameChangedAsync(daisy, "old-name", ct);
        }

        var reading = new WhileReading(async () =>
        {
            await Task.Delay(20, ct); // The clock has moved on since the username was saved.
            await using var theirs = NewContext();
            await (meanwhile switch
            {
                "new username" => Sync(theirs, nothing).UsernameChangedAsync(daisy, "new-name", ct),
                "no username" => Sync(theirs, nothing).UsernameChangedAsync(daisy, null, ct),
                "read again" => Sync(theirs, nothing).RequestAsync(daisy, ct),
                _ => Task.CompletedTask,
            });
        });
        await using (var db = NewContext())
        {
            Assert.Equal(1, await Sync(db, reading).RunDueAsync(5, ct));
        }

        await using (var db = NewContext())
        {
            var mine = await new MemberCollectionRepository(db).GetAsync(daisy, ct);
            Assert.Equal((username, state), (mine?.BggUsername, mine?.State));
            Assert.Equal(games, string.Join(",", mine?.Entries.Select(e => e.BggId) ?? []));
        }
    }

    private static SyncMemberCollections Sync(GamesDbContext db, IMemberCollectionImport bgg) =>
        new(new MemberCollectionRepository(db), new GameRepository(db), bgg, new NoDetails(), new SqlLease(db, TimeProvider.System), new MemoryGameLoadingProgress(), new NoAccounts(), TimeProvider.System,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<SyncMemberCollections>.Instance);

    /// <summary>BGG, which answers that the member owns Acquire once <paramref name="meanwhile"/> has happened.</summary>
    private sealed class WhileReading(Func<Task> meanwhile) : IMemberCollectionImport
    {
        public async Task<IReadOnlyList<CollectionItem>?> ReadAsync(string bggUsername, CancellationToken ct)
        {
            await meanwhile();
            return [new CollectionItem(5, "Acquire", true, false)];
        }
    }

    private sealed class NoDetails : IGameReference
    {
        public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct) => Task.FromResult<IReadOnlyList<ReferenceSearchHit>>([]);
        public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct) => Task.FromResult<GameReferenceData?>(null);
        public Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) => Task.FromResult<IReadOnlyList<GameReferenceData>>([]);
    }

    private sealed class NoAccounts : IMyAccount
    {
        public Task<MyAccountDto?> GetAsync(PersonId person, CancellationToken ct) => Task.FromResult<MyAccountDto?>(null);
        public Task<Result<MyAccountDto>> SaveAsync(PersonId person, string name, string? bggUsername, CancellationToken ct, string? bgaUsername = null) => throw new NotSupportedException();
        public Task<Result<MyAccountDto>> SetNotificationsEmailAsync(PersonId person, string? email, CancellationToken ct) => throw new NotSupportedException();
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
