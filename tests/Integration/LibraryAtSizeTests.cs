using System.Net;
using GameKnights.Games.Reference.Bgg;
using GameKnights.Games.Reference.Recorded;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #56, FR-007: a large library stays cheap to browse. 3,000 games in a member's collection, in SQLite through the
/// real repository: a page of 50 holds 50 games and takes two commands
/// (GamesAdapters.cs, FindAsync), the same as at any size. Counts, not time (D-2).
/// </summary>
[Trait("Category", "Integration")]
[Collection(BggThrottleCollection.Name)]
public sealed class LibraryAtSizeTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"games-size-{Guid.NewGuid():N}.db");
    private readonly CommandCounter _counter = new();

    private GamesDbContext NewContext() => new(new DbContextOptionsBuilder<GamesDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("games___Migrations"))
        .AddInterceptors(_counter)
        .Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // BggGameReference spaces calls from its last one, held statically for the process. These tests run alone (their
    // collection is not parallel), each clock starts after any earlier one's, and Dispose puts the last call back, so
    // the other BGG tests on the system clock never wait for a fake future.
    private static readonly DateTimeOffset ClockBase = DateTimeOffset.UtcNow.AddYears(1);
    private static int _clocks;

    private static readonly System.Reflection.FieldInfo LastBggCall = typeof(BggGameReference).GetField("_lastCall",
        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
        ?? throw new InvalidOperationException("BggGameReference no longer holds _lastCall; update this test.");

    private static FakeTimeProvider NewClock() => new(ClockBase + TimeSpan.FromDays(60 * Interlocked.Increment(ref _clocks)));

    private async Task SeedAsync(int games)
    {
        var now = DateTimeOffset.UtcNow;
        await using var db = NewContext();
        await db.Database.MigrateAsync(Ct);
        var member = MemberCollection.Start(PersonId.New(), "sizetest", now);
        member.Merge([.. Enumerable.Range(1, games).Select(i => new CollectionItem(100_000 + i, $"Size game {i:D4}", true, i % 7 == 0))], now);
        db.MemberCollections.Add(member);
        db.Games.AddRange(Enumerable.Range(1, games).Select(i => Game.FromReference(
            new GameReferenceData(100_000 + i, $"Size game {i:D4}", null, 2, 5, 4, 60, 2.0m + (i % 30) / 10m, 6.5m, Mechanisms: [$"Mechanism {i % 12}"]), now)));
        await db.SaveChangesAsync(Ct);
    }

    private async Task<(CollectionSlice Slice, int Commands)> PageAsync(int size)
    {
        await SeedAsync(size);
        await using var db = NewContext();
        _counter.Counting = true;
        var slice = await new MemberCollectionRepository(db).FindAsync(ClubCollection.Query(new CollectionFilter(), 0, 50), Ct);
        _counter.Counting = false;
        return (slice, _counter.Count);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_page_of_50_from_3000_games_holds_50_games_and_takes_two_commands()
    {
        var (slice, commands) = await PageAsync(3000);

        Assert.Equal(50, slice.Page.Count);
        Assert.Equal((3000, 3000), (slice.Total, slice.Matching));
        Assert.Equal(2, commands); // With no filter, the games matching are all of them: counted once.
    }

    /// <summary>Counts every call to the game reference, and how many ids each details call asked for.</summary>
    private sealed class CountingReference : IGameReference
    {
        public List<int> DetailCalls { get; } = [];

        public int Calls { get; private set; }

        public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<ReferenceSearchHit>>([]);
        }

        public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult<GameReferenceData?>(LargeCollection.Details(bggId));
        }

        public Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
        {
            Calls++;
            DetailCalls.Add(bggIds.Count);
            return Task.FromResult<IReadOnlyList<GameReferenceData>>([.. bggIds.Select(LargeCollection.Details)]);
        }
    }

    private sealed class AlwaysLease : ILease
    {
        public Task<bool> TryAcquireAsync(string name, TimeSpan duration, CancellationToken ct) => Task.FromResult(true);
    }

    /// <summary>Nobody has an account: these syncs start from the collections recorded.</summary>
    private sealed class NoAccounts : IMyAccount
    {
        public Task<MyAccountDto?> GetAsync(PersonId person, CancellationToken ct) => Task.FromResult<MyAccountDto?>(null);
        public Task<Result<MyAccountDto>> SaveAsync(PersonId person, string name, string? bggUsername, CancellationToken ct, string? bgaUsername = null) => throw new NotSupportedException();
        public Task<Result<MyAccountDto>> SetNotificationsEmailAsync(PersonId person, string? email, CancellationToken ct) => throw new NotSupportedException();
    }

    /// <summary>Counts every read of a member's BGG collection.</summary>
    private sealed class CountingImport(IMemberCollectionImport inner) : IMemberCollectionImport
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<CollectionItem>?> ReadAsync(string bggUsername, CancellationToken ct)
        {
            Calls++;
            return inner.ReadAsync(bggUsername, ct);
        }
    }

    private static SyncMemberCollections Sync(GamesDbContext db, IMemberCollectionImport import, IGameReference reference, TimeProvider clock) =>
        new(new MemberCollectionRepository(db), new GameRepository(db), import, reference, new AlwaysLease(), new MemoryGameLoadingProgress(), new NoAccounts(), clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<SyncMemberCollections>.Instance);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_first_sync_of_2730_games_stores_them_all_and_fetches_at_most_40_details_a_run_only_inside_the_sync()
    {
        var clock = NewClock();
        var person = PersonId.New();
        var recorded = new RecordedCollections();
        recorded.Record(LargeCollection.Username, LargeCollection.Items());
        var reference = new CountingReference();
        var import = new CountingImport(recorded);
        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync(Ct);
            var sync = Sync(db, import, reference, clock);
            await sync.UsernameChangedAsync(person, LargeCollection.Username, Ct);
            await sync.RequestAsync(person, Ct);
        }

        Assert.Equal((0, 0), (import.Calls, reference.Calls)); // Linking and asking for a sync call nothing; only the worker's run does.

        await using (var db = NewContext())
        {
            Assert.Equal(1, await Sync(db, import, reference, clock).RunDueAsync(5, Ct));
        }

        await using (var check = NewContext())
        {
            Assert.Equal(2730, await check.CollectionEntries.CountAsync(Ct));
            Assert.Equal(SyncMemberCollections.DetailsPerRun, await check.Games.CountAsync(Ct));
        }

        await using (var db = NewContext())
        {
            await Sync(db, import, reference, clock).RunDueAsync(5, Ct);
        }

        Assert.Equal(1, import.Calls); // Synced: not due again until tomorrow.

        // Browsing never calls BGG: LibraryBrowsingTests, through the whole host.


        Assert.All(reference.DetailCalls, ids => Assert.True(ids <= SyncMemberCollections.DetailsPerRun, $"{ids} details in one run."));
        Assert.Equal([40, 40], reference.DetailCalls);
        Assert.Equal(2, reference.Calls);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Five_failed_syncs_park_the_collection_for_a_day_and_keep_its_last_good_read()
    {
        var clock = NewClock();
        var person = PersonId.New();
        var recorded = new RecordedCollections();
        recorded.Record(LargeCollection.Username, LargeCollection.Items(30));
        await using (var db = NewContext())
        {
            await db.Database.MigrateAsync(Ct);
            var sync = Sync(db, recorded, new CountingReference(), clock);
            await sync.UsernameChangedAsync(person, LargeCollection.Username, Ct);
            await sync.RunDueAsync(5, Ct);
            (await db.MemberCollections.SingleAsync(Ct)).Queue(clock.GetUtcNow());
            await db.SaveChangesAsync(Ct);
        }

        for (var attempt = 1; attempt <= MemberCollection.MaxAttempts; attempt++)
        {
            await using var db = NewContext();
            Assert.Equal(1, await Sync(db, Bgg(new BggReplies { AlwaysQueued = true }, clock, TimeSpan.Zero), new CountingReference(), clock).RunDueAsync(5, Ct));
            var mine = await db.MemberCollections.AsNoTracking().SingleAsync(Ct);
            if (attempt < MemberCollection.MaxAttempts)
            {
                Assert.Equal(CollectionSyncState.Queued, mine.State);
                clock.SetUtcNow(mine.DueAt);
            }
        }

        await using var after = NewContext();
        var parked = await after.MemberCollections.AsNoTracking().SingleAsync(Ct);
        Assert.Equal(CollectionSyncState.Failed, parked.State);
        Assert.Equal(clock.GetUtcNow() + TimeSpan.FromDays(1), parked.DueAt);
        Assert.Equal(30, await after.CollectionEntries.CountAsync(Ct));
        Assert.Equal(0, await Sync(after, Bgg(new BggReplies { AlwaysQueued = true }, clock, TimeSpan.Zero), new CountingReference(), clock).RunDueAsync(5, Ct));
    }

    /// <summary>Answers BGG's way: a queue of status-only replies (202 queued, 429 rate limited), then the recorded game.</summary>
    private sealed class BggReplies(params HttpStatusCode[] before) : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _before = new(before);

        public int Requests { get; private set; }

        public bool AlwaysQueued { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var status = AlwaysQueued ? HttpStatusCode.Accepted : _before.TryDequeue(out var next) ? next : HttpStatusCode.OK;
            return Task.FromResult(Replay(status));
        }

        /// <summary>BGG's reply as recorded under Bgg/: queued (202), rate limited (429) or the game (200).</summary>
        private static HttpResponseMessage Replay(HttpStatusCode status) => new(status)
        {
            Content = new StringContent(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Bgg", status switch
            {
                HttpStatusCode.Accepted => "reply-202-queued.xml",
                HttpStatusCode.TooManyRequests => "reply-429-rate-limited.xml",
                _ => "thing-230802.xml",
            }))),
        };
    }

    private static BggGameReference Bgg(HttpMessageHandler handler, TimeProvider clock, TimeSpan retryDelay) =>
        new(new HttpClient(handler),
            Options.Create(new BggOptions { Token = "test-token", MinimumInterval = TimeSpan.Zero, RetryDelay = retryDelay }),
            clock,
            NullLogger<BggGameReference>.Instance);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task BGG_queued_then_rate_limited_then_answering_is_read_and_always_queued_fails_after_its_retries()
    {
        // The waits between tries are a minute each on a controllable clock: the test moves the clock, not real time.
        var clock = NewClock();
        // Each retry waits RetryDelay x its number on that clock: 1 + 2 minutes here, 1 + 2 + ... + Retries when always queued.
        var recovering = new BggReplies(HttpStatusCode.Accepted, HttpStatusCode.TooManyRequests);
        var started = clock.GetUtcNow();
        Assert.Equal("Azul", (await OnClockAsync(clock, Bgg(recovering, clock, TimeSpan.FromMinutes(1)).GetManyAsync([230802], Ct))).Single().Name);
        Assert.Equal(3, recovering.Requests);
        Assert.True(clock.GetUtcNow() - started >= TimeSpan.FromMinutes(1 + 2), $"BGG was retried after {clock.GetUtcNow() - started}, without its delay.");

        var stuck = new BggReplies { AlwaysQueued = true };
        var retries = new BggOptions().Retries;
        started = clock.GetUtcNow();
        await Assert.ThrowsAsync<BggUnavailableException>(() => OnClockAsync(clock, Bgg(stuck, clock, TimeSpan.FromMinutes(1)).GetManyAsync([230802], Ct)));
        Assert.Equal(retries + 1, stuck.Requests);
        Assert.True(clock.GetUtcNow() - started >= TimeSpan.FromMinutes(retries * (retries + 1) / 2), $"BGG gave up after {clock.GetUtcNow() - started}, without its delays.");
    }

    /// <summary>Moves the controllable clock on a minute at a time until the call finishes.</summary>
    private static async Task<T> OnClockAsync<T>(FakeTimeProvider clock, Task<T> call)
    {
        for (var i = 0; i < 1000 && !call.IsCompleted; i++)
        {
            await Task.Yield();
            clock.Advance(TimeSpan.FromMinutes(1));
        }

        return await call;
    }

    public void Dispose()
    {
        LastBggCall.SetValue(null, DateTimeOffset.MinValue);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_file); } catch (IOException) { }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class BggThrottleCollection
{
    public const string Name = "BGG throttle on a fake clock";
}
