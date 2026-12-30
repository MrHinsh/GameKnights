using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Logging;

namespace GameKnights.Tests.Unit.Games;

/// <summary>
/// Members' BGG collections (T236, T240, T241): the sync maps BGG's collection to owned and want-to-play games, merges
/// each read, retries what BGG keeps queued, and feeds the Collection and the hosts' counts. A fake BGG, never the
/// live one. People and games are from tests/assets/senario-democracy-01.json.
/// </summary>
public class MemberCollectionSyncTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // From senario-democracy-01.json: members and games (bggId, name).
    private static readonly PersonId Bella = PersonId.New();
    private static readonly PersonId Callum = PersonId.New();
    private static readonly PersonId Daisy = PersonId.New();
    private static readonly (int Id, string Name) Acquire = (5, "Acquire"), Bohnanza = (11, "Bohnanza"), Catan = (13, "Catan");

    private static CollectionItem Own((int Id, string Name) g, bool want = false) => new(g.Id, g.Name, true, want);
    private static CollectionItem Want((int Id, string Name) g) => new(g.Id, g.Name, false, true);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Collections : IMemberCollectionRepository
    {
        public List<MemberCollection> All { get; } = [];
        public FindAGameTests.Games? Games { get; set; }
        public Task<MemberCollection?> GetAsync(PersonId person, CancellationToken ct) => Task.FromResult(All.FirstOrDefault(c => c.PersonId == person));
        public Task<IReadOnlyList<MemberCollection>> GetDueAsync(DateTimeOffset now, int take, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MemberCollection>>(All.Where(c => c.IsDue(now)).OrderBy(c => c.DueAt).Take(take).ToList());
        public Task<IReadOnlyList<CollectionEntry>> GetEntriesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<CollectionEntry>>(All.SelectMany(c => c.Entries).ToList());
        public Task<IReadOnlyList<CollectionEntry>> GetEntriesForAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CollectionEntry>>(All.SelectMany(c => c.Entries).Where(e => bggIds.Contains(e.BggId)).ToList());
        public Task<IReadOnlyList<int>> GetMissingDetailsAsync(IReadOnlyCollection<int> except, int take, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<int>>(All.SelectMany(c => c.Entries).Select(e => e.BggId).Distinct()
                .Where(id => !except.Contains(id) && (Games is null || Games.All.All(g => g.BggId != id))).Order().Take(take).ToList());
        public Task<IReadOnlyList<(PersonId Person, DateTimeOffset? LastSyncedAt)>> GetLinkedAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(PersonId Person, DateTimeOffset? LastSyncedAt)>>([.. All.Select(c => (c.PersonId, c.LastSyncedAt))]);
        public void Add(MemberCollection collection) => All.Add(collection);
        public void Remove(MemberCollection collection) => All.Remove(collection);
        public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => change();
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;

        // The store's query in memory; the SQL one is tested against SQLite in Integration (CollectionQueryTests).
        public Task<WantToPlaySlice> FindWantedAsync(string? name, int skip, int take, CancellationToken ct)
        {
            var rows = All.SelectMany(c => c.Entries).Where(e => e.WantToPlay && (name is null || e.Name.Contains(name, StringComparison.OrdinalIgnoreCase)))
                .GroupBy(e => e.BggId).OrderByDescending(g => g.Count()).ThenBy(g => g.First().Name, StringComparer.OrdinalIgnoreCase).Select(g => g.Key).ToList();
            return Task.FromResult(new WantToPlaySlice([.. rows.Skip(skip).Take(take)], rows.Count));
        }

        public Task<IReadOnlyList<PersonId>> GetCollectionOwnersAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PersonId>>([.. All.SelectMany(c => c.Entries).Where(e => e.Owned).Select(e => e.PersonId)
                .Concat((Games?.All ?? []).Where(g => g.BggId is null).Select(g => g.AddedBy).OfType<PersonId>()).Distinct()]);

        public async Task<int> CountMatchingAsync(CollectionSearch q, CancellationToken ct) => (await FindAsync(q, ct)).Matching;

        public Task<IReadOnlyList<string>> GetCollectionMechanismsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. (Games?.All ?? []).Where(g => g.BggId is null || All.SelectMany(c => c.Entries).Any(e => e.Owned && e.BggId == g.BggId))
                .SelectMany(g => g.Mechanisms).Distinct().Order(StringComparer.OrdinalIgnoreCase)]);

        public async Task<CollectionSyncDto?> GetStatusAsync(PersonId person, CancellationToken ct) => (await GetAsync(person, ct))?.ToDto();

        public async Task<IReadOnlyList<string>> GetWantedNamesAsync(PersonId person, CancellationToken ct) =>
            [.. (await GetAsync(person, ct))?.Entries.Where(e => e.WantToPlay).Select(e => e.Name) ?? []];

        public Task<CollectionSlice> FindAsync(CollectionSearch q, CancellationToken ct)
        {
            var entries = All.SelectMany(c => c.Entries).ToList();
            var owned = entries.Where(e => e.Owned).ToList();
            var games = Games?.All ?? [];
            var rows = owned.GroupBy(e => e.BggId).Select(g =>
                {
                    var game = games.FirstOrDefault(x => x.BggId == g.Key);
                    return (Key: new CollectionKey(g.Key, null), Name: game?.Name ?? g.Min(e => e.Name)!, Game: game, Owners: g.Select(e => e.PersonId).ToList());
                })
                .Concat(games.Where(g => g.BggId is null).Select(g => (Key: new CollectionKey(null, g.Id), g.Name, Game: (Game?)g, Owners: g.AddedBy is { } a ? [a] : new List<PersonId>())))
                .ToList();
            var w = (Func<Game?, decimal>)(g => g?.Weight ?? 0m);
            var matching = rows.Where(r =>
                !q.MatchesNothing
                && (q.Name is null || r.Name.Contains(q.Name, StringComparison.OrdinalIgnoreCase))
                && (q.Weights.Count == 0 || q.Weights.Any(x => x.Holds(w(r.Game))))
                && (q.Owners.Count == 0 || q.Owners.Any(r.Owners.Contains))
                && (q.Mechanisms.Count == 0 || q.Mechanisms.Any((r.Game?.Mechanisms ?? []).Contains))
                && (q.Types.Count == 0 && !q.Unclassified || (r.Game?.GameTypes ?? []).Any(q.Types.Contains) || q.Unclassified && (r.Game?.GameTypes ?? []).Count == 0))
                .OrderByDescending(r => q.Sort == GameSorts.MostWanted ? entries.Count(e => e.WantToPlay && e.BggId == r.Key.BggId) : 0)
                .ThenBy(r => q.Sort == GameSorts.ByHost ? r.Owners.Select(o => (q.HostOrder ?? []).ToList().IndexOf(o)).Where(i => i >= 0).DefaultIfEmpty(int.MaxValue).Min() : 0)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
            return Task.FromResult(new CollectionSlice(
                [.. matching.Skip(q.Skip).Take(q.Take).Select(r => r.Key)], rows.Count, matching.Count));
        }
    }

    private sealed class AlwaysLease : ILease
    {
        public Task<bool> TryAcquireAsync(string name, TimeSpan duration, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class Names : IPeopleQueries
    {
        private readonly Dictionary<PersonId, string> _names = new() { [Bella] = "Bella Baker", [Callum] = "Callum Carter", [Daisy] = "Daisy Dawson" };
        public Task<PersonSummary?> GetAsync(PersonId id, CancellationToken ct) => Task.FromResult<PersonSummary?>(null);
        public Task<IReadOnlyDictionary<PersonId, PersonSummary>> GetManyAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<PersonId, PersonSummary>>(ids.Where(_names.ContainsKey).ToDictionary(i => i, i => new PersonSummary(i, _names[i], PersonKindDto.Account)));
        public Task<IReadOnlyList<PersonSummary>> GetNameOnlyMembersAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PersonSummary>>([]);
        public Task<IReadOnlyList<PersonSummary>> GetAccountsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PersonSummary>>([]);
        public Task<int> CountPeopleAsync(CancellationToken ct) => Task.FromResult(_names.Count);
        public Task<string?> GetEmailAsync(PersonId id, CancellationToken ct) => Task.FromResult<string?>(null);
        public Task<string?> GetNotificationsEmailAsync(PersonId id, CancellationToken ct) => Task.FromResult<string?>(null);
        public Task<IReadOnlyDictionary<PersonId, string>> GetEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<PersonId, string>>(new Dictionary<PersonId, string>());
        public Task<IReadOnlyDictionary<PersonId, string>> GetNotificationsEmailsAsync(IEnumerable<PersonId> ids, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<PersonId, string>>(new Dictionary<PersonId, string>());
        public Task<PersonSummary?> GetBySignInAsync(string provider, string subject, CancellationToken ct) => Task.FromResult<PersonSummary?>(null);
        public Task<IReadOnlyList<MergedName>> GetMergedNamesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<MergedName>>([]);
    }

    /// <summary>What was logged: the failure and the words.</summary>
    private sealed class RecordingLog : ILogger<SyncMemberCollections>
    {
        public List<(Exception? Failure, string Text)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((exception, formatter(state, exception)));
    }

    private sealed class World
    {
        public Clock Clock { get; } = new();
        public Collections Collections { get; } = new();
        public FindAGameTests.Games Games { get; } = new();
        public FakeBggCollections Bgg { get; } = new();
        public FakeGameReference Reference { get; } = new();
        public FakeGameLoadingProgress Progress { get; } = new();
        public Accounts Accounts { get; } = new();
        public RecordingLog Log { get; } = new();
        public SyncMemberCollections Sync { get; }
        public ClubCollection Club { get; }

        public World()
        {
            Collections.Games = Games;
            foreach (var (id, name) in new[] { Acquire, Bohnanza, Catan })
            {
                Reference.Games[id] = new GameReferenceData(id, name, null, 2, 5, 4, 60, 2.3m, 7.2m);
            }

            Sync = new SyncMemberCollections(Collections, Games, Bgg, Reference, new AlwaysLease(), Progress, Accounts, Clock, Log);
            Club = new ClubCollection(Collections, Games, new Names());
        }
    }

    [Fact]
    public void A_merge_keeps_owned_and_wanted_games_joins_copies_and_drops_what_BGG_no_longer_lists()
    {
        var now = DateTimeOffset.UnixEpoch;
        var mine = MemberCollection.Start(Bella, "bella", now);
        mine.Merge([Own(Acquire), Own(Acquire), Want(Bohnanza), new CollectionItem(Catan.Id, Catan.Name, false, false)], now);

        Assert.Equal([Acquire.Id, Bohnanza.Id], mine.Entries.Select(e => e.BggId).Order());
        Assert.Equal(CollectionSyncState.Synced, mine.State);
        Assert.Equal(now + MemberCollection.SyncEvery, mine.DueAt);

        var merge = mine.Merge([Own(Acquire, want: true)], now.AddDays(1));
        Assert.Equal(new CollectionMerge(0, 1, 1), merge);
        var only = Assert.Single(mine.Entries);
        Assert.True(only.Owned && only.WantToPlay);
    }

    [Fact]
    public async Task Saving_a_username_queues_a_sync_that_reads_BGG_and_fetches_missing_details()
    {
        var w = new World();
        w.Bgg.Users["bella"] = [Own(Acquire), Want(Catan)];

        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        Assert.Equal("Queued", (await w.Sync.GetStatusAsync(Bella, Ct))!.State);

        Assert.Equal(1, await w.Sync.RunDueAsync(5, Ct));
        var status = (await w.Sync.GetStatusAsync(Bella, Ct))!;
        Assert.Equal("Synced", status.State);
        Assert.Equal([(Acquire.Id, true, false), (Catan.Id, false, true)], w.Collections.All.Single().Entries.Select(e => (e.BggId, e.Owned, e.WantToPlay)).Order());
        Assert.Equal([Acquire.Id, Catan.Id], w.Games.All.Select(g => g.BggId!.Value).Order());

        // Not due again until the nightly re-read.
        Assert.Equal(0, await w.Sync.RunDueAsync(5, Ct));
        w.Clock.Now += MemberCollection.SyncEvery;
        Assert.Equal(1, await w.Sync.RunDueAsync(5, Ct));
    }

    [Fact]
    public async Task A_queued_answer_from_BGG_is_retried_with_a_growing_wait_and_then_parked_keeping_the_last_good_read()
    {
        var w = new World();
        w.Bgg.Users["callum"] = [Own(Bohnanza)];
        await w.Sync.UsernameChangedAsync(Callum, "callum", Ct);
        await w.Sync.RunDueAsync(5, Ct);
        await w.Sync.RequestAsync(Callum, Ct);

        w.Bgg.Queued = true;
        var waits = new List<TimeSpan>();
        for (var i = 0; i < MemberCollection.MaxAttempts; i++)
        {
            Assert.Equal(1, await w.Sync.RunDueAsync(5, Ct));
            var mine = w.Collections.All.Single();
            waits.Add(mine.DueAt - w.Clock.Now);
            w.Clock.Now = mine.DueAt;
        }

        Assert.True(waits.Take(MemberCollection.MaxAttempts - 1).Zip(waits.Skip(1).Take(MemberCollection.MaxAttempts - 2)).All(p => p.Second > p.First));
        var status = (await w.Sync.GetStatusAsync(Callum, Ct))!;
        Assert.Equal("Failed", status.State);
        Assert.NotNull(status.Problem);
        Assert.Equal([Bohnanza.Id], w.Collections.All.Single().Entries.Where(e => e.Owned).Select(e => e.BggId));
    }

    [Fact]
    public async Task An_unknown_username_is_parked_with_a_message_and_a_cleared_username_drops_the_members_games()
    {
        var w = new World();
        await w.Sync.UsernameChangedAsync(Daisy, "nobody-here", Ct);
        await w.Sync.RunDueAsync(5, Ct);
        Assert.Contains("no user called", (await w.Sync.GetStatusAsync(Daisy, Ct))!.Problem);

        await w.Sync.UsernameChangedAsync(Daisy, null, Ct);
        Assert.Null(await w.Sync.GetStatusAsync(Daisy, Ct));
        Assert.False((await w.Sync.RequestAsync(Daisy, Ct)).IsSuccess);
    }

    [Fact]
    public async Task Counts_name_who_wants_and_who_owns_each_game_and_follow_the_latest_read()
    {
        var w = new World();
        w.Bgg.Users["bella"] = [Own(Acquire), Want(Catan)];
        w.Bgg.Users["callum"] = [Want(Catan), Own(Bohnanza)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        await w.Sync.UsernameChangedAsync(Callum, "callum", Ct);
        await w.Sync.RunDueAsync(5, Ct);

        var interest = await w.Club.InterestAsync([Catan.Id, Acquire.Id], Ct);
        Assert.Equal(["Bella Baker", "Callum Carter"], interest[Catan.Id].WantToPlay.Select(p => p.Name));
        Assert.Empty(interest[Catan.Id].Owners);
        Assert.Equal(["Bella Baker"], interest[Acquire.Id].Owners.Select(p => p.Name));

        // Removed on BGG: gone after the next read.
        w.Bgg.Users["callum"] = [Own(Bohnanza)];
        await w.Sync.RequestAsync(Callum, Ct);
        await w.Sync.RunDueAsync(5, Ct);
        Assert.Equal(["Bella Baker"], (await w.Club.InterestAsync([Catan.Id], Ct))[Catan.Id].WantToPlay.Select(p => p.Name));
        Assert.Equal(["Catan"], await w.Club.WantToPlayOfAsync(Bella, Ct));
        Assert.Empty(await w.Club.WantToPlayOfAsync(Callum, Ct));
    }

    [Fact]
    public async Task The_collection_lists_owned_games_and_games_not_on_BGG_filtered_by_owner_and_name()
    {
        var w = new World();
        w.Bgg.Users["bella"] = [Own(Acquire), Want(Catan)];
        w.Bgg.Users["callum"] = [Own(Acquire), Own(Bohnanza)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        await w.Sync.UsernameChangedAsync(Callum, "callum", Ct);
        await w.Sync.UsernameChangedAsync(Daisy, null, Ct); // no username: adds nothing
        await w.Sync.RunDueAsync(5, Ct);
        w.Games.Add(Game.NotOnBgg(new OwnGameInput("Club-made game", 3, 6, 40), Daisy, w.Clock.Now));

        Task<CollectionPageDto> Page(CollectionFilter filter) => w.Club.GetPageAsync(filter, includeMechanisms: false, includeOwners: false, Ct);

        var all = await Page(new CollectionFilter());
        Assert.Null(all.Owners);
        Assert.Null(all.Mechanisms);
        var choices = await w.Club.GetPageAsync(new CollectionFilter(Name: "bohn"), includeMechanisms: true, includeOwners: true, Ct);
        Assert.Equal(["Bella Baker", "Callum Carter", "Daisy Dawson"], choices.Owners!.Select(o => o.Name));
        Assert.NotNull(choices.Mechanisms);
        Assert.Equal(1, await w.Club.CountMatchingAsync(new CollectionFilter(Name: "bohn"), Ct));
        Assert.Equal(["Acquire", "Bohnanza", "Club-made game"], all.Games.Select(g => g.Name));
        Assert.Equal(["Bella Baker", "Callum Carter"], all.Games[0].Interest.Owners.Select(o => o.Name));
        Assert.Equal("Daisy Dawson", all.Games[2].AddedBy!.Name);
        Assert.Null(all.Games[2].BggId);

        var bellas = await Page(new CollectionFilter(Owners: [Bella]));
        Assert.Equal(["Acquire"], bellas.Games.Select(g => g.Name));
        Assert.Equal(3, bellas.Total);
        Assert.Equal(1, (await Page(new CollectionFilter(Name: "bohn"))).Matching);

        // Several owners: a game any of them owns; with a name too, both must match.
        Assert.Equal(["Acquire", "Bohnanza", "Club-made game"], (await Page(new CollectionFilter(Owners: [Bella, Callum, Daisy]))).Games.Select(g => g.Name));
        Assert.Equal(["Bohnanza"], (await Page(new CollectionFilter(Name: "bohn", Owners: [Bella, Callum]))).Games.Select(g => g.Name));
        Assert.Equal(["Club-made game"], (await Page(new CollectionFilter(Owners: [Daisy], Complexities: ["Light", WeightBands.NotRated]))).Games.Select(g => g.Name));
    }

    [Fact]
    public void The_collection_query_ORs_values_within_a_filter_and_keeps_single_values_working()
    {
        var q = ClubCollection.Query(CollectionQuery.Filter(null, ["Light", " Heavy ", "Light", ""], [Bella.Value, Bella.Value], ["Trading"], 1), 0, 24);
        Assert.Equal([new WeightRange(Over: 0m, Below: 2.0m), new WeightRange(From: 3.0m, Below: 4.0m)], q.Weights);
        Assert.False(q.MatchesNothing);
        Assert.Equal([Bella], q.Owners);
        Assert.Equal(["Trading"], q.Mechanisms);
        Assert.True(ClubCollection.Query(new CollectionFilter(Complexities: ["Enormous"]), 0, 24).MatchesNothing);
        Assert.False(ClubCollection.Query(new CollectionFilter(Complexities: ["Enormous", "Medium"]), 0, 24).MatchesNothing);
        Assert.Empty(ClubCollection.Query(new CollectionFilter(), 0, 24).Weights);
    }

    private sealed class Records : IMergeRecords<MemberCollection>
    {
        public List<MergeRecord> All { get; } = [];
        public void Add(PersonId from, PersonId to, string payload, DateTimeOffset at) =>
            All.Add(new MergeRecord { Id = Guid.NewGuid(), Kind = nameof(MemberCollection), From = from.Value, To = to.Value, Payload = payload, At = at });
        public Task<MergeRecord?> FindAsync(PersonId from, PersonId to, CancellationToken ct) =>
            Task.FromResult(All.Where(r => r.From == from.Value && r.To == to.Value && r.UndoneAt == null).OrderByDescending(r => r.At).FirstOrDefault());
        public Task<IReadOnlyList<MergeRecord>> GetMergedIntoAsync(PersonId to, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MergeRecord>>([.. All.Where(r => r.To == to.Value && r.UndoneAt == null).OrderByDescending(r => r.At)]);
    }

    /// <summary>The BGG usernames on people's accounts.</summary>
    private sealed class Accounts : IMyAccount
    {
        public Dictionary<PersonId, string> BggUsernames { get; } = [];
        public bool Unreadable { get; set; }
        public Task<MyAccountDto?> GetAsync(PersonId person, CancellationToken ct) =>
            Unreadable ? throw new InvalidOperationException("The account could not be read.") : Task.FromResult<MyAccountDto?>(new(person, "A member", null, BggUsernames.GetValueOrDefault(person), null, "", ""));
        public Task<Result<MyAccountDto>> SaveAsync(PersonId person, string name, string? bggUsername, CancellationToken ct, string? bgaUsername = null) => throw new NotSupportedException();
        public Task<Result<MyAccountDto>> SetNotificationsEmailAsync(PersonId person, string? email, CancellationToken ct) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_undo_reads_the_username_the_account_has_saved_since_the_claim(bool hadOneBefore)
    {
        var w = new World();
        var records = new Records();
        var accounts = new Accounts();
        w.Bgg.Users["bella"] = [Want(Catan)];
        w.Bgg.Users["old"] = [Want(Bohnanza)];
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        if (hadOneBefore)
        {
            await w.Sync.UsernameChangedAsync(Daisy, "old", Ct);
        }

        await w.Sync.RunDueAsync(5, Ct);
        await new MoveMergedCollections(w.Collections, records, w.Clock)
            .HandleAsync(new PeopleMerged(Bella, Daisy, Daisy, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        accounts.BggUsernames[Daisy] = "daisy";
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);

        await new UndoMergedCollections(w.Collections, records, accounts, w.Clock).HandleAsync(new NameClaimUndone(Daisy, Bella, Callum), Ct);
        var status = (await w.Sync.GetStatusAsync(Daisy, Ct))!;
        Assert.Equal(("daisy", "Queued"), (status.BggUsername, status.State));

        await w.Sync.RunDueAsync(5, Ct);
        Assert.Equal(["Acquire"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
        Assert.Equal(["Catan"], await w.Club.WantToPlayOfAsync(Bella, Ct));
    }

    [Fact]
    public async Task An_undo_whose_account_read_fails_changes_nothing_and_can_be_tried_again()
    {
        var w = new World();
        var records = new Records();
        w.Bgg.Users["bella"] = [Want(Catan)];
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        await w.Sync.RunDueAsync(5, Ct);
        await new MoveMergedCollections(w.Collections, records, w.Clock)
            .HandleAsync(new PeopleMerged(Bella, Daisy, Daisy, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        var undo = new UndoMergedCollections(w.Collections, records, w.Accounts, w.Clock);
        var undone = new NameClaimUndone(Daisy, Bella, Callum);

        w.Accounts.BggUsernames[Daisy] = "daisy";
        w.Accounts.Unreadable = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => undo.HandleAsync(undone, Ct));
        Assert.Null(records.All.Single().UndoneAt);
        Assert.Equal(["Acquire"], await w.Club.WantToPlayOfAsync(Daisy, Ct));

        w.Accounts.Unreadable = false;
        await undo.HandleAsync(undone, Ct);
        Assert.Equal(["Acquire"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
        Assert.Equal(["Catan"], await w.Club.WantToPlayOfAsync(Bella, Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_undo_follows_the_accounts_username_as_it_is_now(bool nameOnlyHadOne)
    {
        var w = new World();
        var records = new Records();
        w.Bgg.Users["bella"] = [Want(Catan)];
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        if (nameOnlyHadOne)
        {
            await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        }

        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        await w.Sync.RunDueAsync(5, Ct);
        await new MoveMergedCollections(w.Collections, records, w.Clock)
            .HandleAsync(new PeopleMerged(Bella, Daisy, Daisy, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        await w.Sync.UsernameChangedAsync(Daisy, null, Ct);

        await new UndoMergedCollections(w.Collections, records, w.Accounts, w.Clock).HandleAsync(new NameClaimUndone(Daisy, Bella, Callum), Ct);

        Assert.Null(await w.Sync.GetStatusAsync(Daisy, Ct));
        Assert.Equal(nameOnlyHadOne ? ["Catan"] : [], await w.Club.WantToPlayOfAsync(Bella, Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_undo_leaves_the_account_what_came_with_a_name_merged_into_it_since(bool nameOnlyHadOne)
    {
        var w = new World();
        var records = new Records();
        var move = new MoveMergedCollections(w.Collections, records, w.Clock);
        w.Bgg.Users["bella"] = [Want(Catan)];
        w.Bgg.Users["callum"] = [Want(Bohnanza)];
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        if (nameOnlyHadOne)
        {
            await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        }

        await w.Sync.UsernameChangedAsync(Callum, "callum", Ct);
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        await w.Sync.RunDueAsync(5, Ct);
        await move.HandleAsync(new PeopleMerged(Bella, Daisy, Daisy, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        await w.Sync.UsernameChangedAsync(Daisy, null, Ct);
        await move.HandleAsync(new PeopleMerged(Callum, Daisy, Bella, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);

        await new UndoMergedCollections(w.Collections, records, w.Accounts, w.Clock).HandleAsync(new NameClaimUndone(Daisy, Bella, Callum), Ct);

        Assert.Equal(["Bohnanza"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
        Assert.Equal(nameOnlyHadOne ? ["Catan"] : [], await w.Club.WantToPlayOfAsync(Bella, Ct));
    }

    [Theory]
    [InlineData("callum")]
    [InlineData("bella")] // both names with one BGG username
    public async Task An_undo_leaves_the_account_the_collection_of_another_name_still_merged_into_it(string others)
    {
        var w = new World();
        var records = new Records();
        var move = new MoveMergedCollections(w.Collections, records, w.Clock);
        w.Bgg.Users["bella"] = [Want(Catan)];
        w.Bgg.Users["callum"] = [Want(Bohnanza)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        await w.Sync.UsernameChangedAsync(Callum, others, Ct);
        await w.Sync.RunDueAsync(5, Ct);
        await move.HandleAsync(new PeopleMerged(Bella, Daisy, Daisy, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        await move.HandleAsync(new PeopleMerged(Callum, Daisy, Bella, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);

        await new UndoMergedCollections(w.Collections, records, w.Accounts, w.Clock).HandleAsync(new NameClaimUndone(Daisy, Bella, Callum), Ct);

        Assert.Equal(others, (await w.Sync.GetStatusAsync(Daisy, Ct))?.BggUsername);
        Assert.Equal([others == "callum" ? "Bohnanza" : "Catan"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
        Assert.Equal(["Catan"], await w.Club.WantToPlayOfAsync(Bella, Ct));
    }

    [Fact]
    public async Task An_undo_gives_an_account_that_has_removed_its_username_no_other_names_collection()
    {
        var w = new World();
        var records = new Records();
        var move = new MoveMergedCollections(w.Collections, records, w.Clock);
        w.Bgg.Users["bella"] = [Want(Catan)];
        w.Bgg.Users["callum"] = [Want(Bohnanza)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        await w.Sync.UsernameChangedAsync(Callum, "callum", Ct);
        await w.Sync.RunDueAsync(5, Ct);
        await move.HandleAsync(new PeopleMerged(Bella, Daisy, Daisy, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        await move.HandleAsync(new PeopleMerged(Callum, Daisy, Bella, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        await w.Sync.UsernameChangedAsync(Daisy, null, Ct);

        await new UndoMergedCollections(w.Collections, records, w.Accounts, w.Clock).HandleAsync(new NameClaimUndone(Daisy, Bella, Callum), Ct);

        Assert.Null(await w.Sync.GetStatusAsync(Daisy, Ct));
        Assert.Equal(["Catan"], await w.Club.WantToPlayOfAsync(Bella, Ct));
    }

    [Theory]
    [InlineData("found")]
    [InlineData("unknown")]
    [InlineData("failed")]
    public async Task A_username_changed_while_the_old_one_is_read_stays_queued_with_none_of_the_answer(string answer)
    {
        var w = new World();
        if (answer == "found")
        {
            w.Bgg.Users["old"] = [Want(Bohnanza)];
        }

        w.Bgg.Users["daisy"] = [Want(Acquire)];
        await w.Sync.UsernameChangedAsync(Daisy, "old", Ct);
        w.Bgg.Meanwhile = async () =>
        {
            w.Bgg.Queued = answer == "failed";
            await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        };

        await w.Sync.RunDueAsync(5, Ct);

        var status = (await w.Sync.GetStatusAsync(Daisy, Ct))!;
        Assert.Equal(("daisy", "Queued", null), (status.BggUsername, status.State, status.Problem));
        Assert.Empty(await w.Club.WantToPlayOfAsync(Daisy, Ct));

        w.Bgg.Queued = false;
        await w.Sync.RunDueAsync(5, Ct);
        Assert.Equal(["Acquire"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
    }

    [Fact]
    public async Task A_username_removed_while_it_is_read_stays_removed()
    {
        var w = new World();
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        w.Bgg.Meanwhile = () => w.Sync.UsernameChangedAsync(Daisy, null, Ct);

        await w.Sync.RunDueAsync(5, Ct);

        Assert.Null(await w.Sync.GetStatusAsync(Daisy, Ct));
    }

    [Theory]
    [InlineData("found")]
    [InlineData("unknown")]
    [InlineData("failed")]
    public async Task A_read_asked_for_while_the_collection_is_being_read_is_done_again_at_once(string answer)
    {
        var w = new World();
        if (answer != "unknown")
        {
            w.Bgg.Users["daisy"] = [Want(Acquire)];
        }

        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        w.Bgg.Meanwhile = async () =>
        {
            w.Bgg.Queued = answer == "failed";
            w.Clock.Now += TimeSpan.FromSeconds(5);
            await w.Sync.RequestAsync(Daisy, Ct);
        };

        await w.Sync.RunDueAsync(5, Ct);

        var status = (await w.Sync.GetStatusAsync(Daisy, Ct))!;
        Assert.Equal(("Queued", null), (status.State, status.Problem));
        Assert.Equal(answer == "found" ? ["Acquire"] : [], await w.Club.WantToPlayOfAsync(Daisy, Ct));

        w.Bgg.Queued = false;
        w.Bgg.Users["daisy"] = [Want(Acquire), Want(Catan)];
        Assert.Equal(1, await w.Sync.RunDueAsync(5, Ct));
        Assert.Equal(["Acquire", "Catan"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
        Assert.Equal(0, await w.Sync.RunDueAsync(5, Ct));
    }

    public static TheoryData<string> Breakages => ["no answer in time", "not XML", "cut off"];

    private static Exception Broken(string how) => how switch
    {
        "no answer in time" => new TaskCanceledException("The request timed out.", new TimeoutException()),
        "not XML" => new System.Xml.XmlException("Data at the root level is invalid."),
        _ => new IOException("The response ended early."),
    };

    [Theory]
    [MemberData(nameof(Breakages))]
    public async Task A_collection_that_cant_be_read_is_tried_again_and_does_not_hold_up_the_next(string how)
    {
        var w = new World();
        w.Bgg.Breaks["bella"] = () => Broken(how);
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        w.Clock.Now += TimeSpan.FromSeconds(1);
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);

        Assert.Equal(2, await w.Sync.RunDueAsync(5, Ct));

        var bella = (await w.Sync.GetStatusAsync(Bella, Ct))!;
        Assert.Equal("Queued", bella.State);
        Assert.NotNull(bella.Problem);
        Assert.Equal(w.Clock.Now + MemberCollection.FirstRetry, w.Collections.All.Single(c => c.PersonId == Bella).DueAt);
        Assert.Equal(["Acquire"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
        // Why is in the log, for whoever runs the site, by the person's id and never their name.
        var (failure, text) = Assert.Single(w.Log.Entries);
        Assert.Equal(Broken(how).GetType(), failure!.GetType());
        Assert.Contains(Bella.Value.ToString(), text, StringComparison.Ordinal);
        Assert.DoesNotContain("bella", text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [MemberData(nameof(Breakages))]
    public async Task Game_details_that_cant_be_read_leave_the_collection_read_and_are_fetched_next_time(string how)
    {
        var w = new World();
        w.Reference.Breaks = () => Broken(how);
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);

        Assert.Equal(1, await w.Sync.RunDueAsync(5, Ct));

        Assert.Equal("Synced", (await w.Sync.GetStatusAsync(Daisy, Ct))!.State);
        Assert.Equal(["Acquire"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
        Assert.Empty(w.Games.All);
        Assert.Equal(Broken(how).GetType(), Assert.Single(w.Log.Entries).Failure!.GetType());

        w.Reference.Breaks = null;
        await w.Sync.RunDueAsync(5, Ct);
        Assert.Equal("Acquire", Assert.Single(w.Games.All).Name);
    }

    [Fact]
    public async Task A_collection_game_BGG_does_not_know_is_asked_for_once_and_a_failed_ask_marks_nothing()
    {
        var w = new World();
        w.Bgg.Users["daisy"] = [Own((999, "Not on BGG any more")), Own(Acquire)];
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        w.Reference.Down = true;
        await w.Sync.RunDueAsync(5, Ct);
        Assert.Empty(w.Progress.UnknownBggIds);

        w.Reference.Down = false;
        await w.Sync.RunDueAsync(5, Ct);
        Assert.Equal([999], w.Progress.UnknownBggIds);
        Assert.Equal("Acquire", Assert.Single(w.Games.All).Name);
        Assert.NotNull(w.Games.All[0].BggAnsweredAt);

        // The minute worker's next runs, each with its own scope: nothing is left to ask for.
        var calls = w.Reference.ManyCalls.Count;
        var next = new SyncMemberCollections(w.Collections, w.Games, w.Bgg, w.Reference, new AlwaysLease(), w.Progress, w.Accounts, w.Clock, w.Log);
        await next.RunDueAsync(5, Ct);
        Assert.Equal(calls, w.Reference.ManyCalls.Count);
    }

    [Fact]
    public async Task An_expansion_in_a_collection_is_saved_with_its_mark()
    {
        var w = new World();
        w.Reference.Games[926] = new GameReferenceData(926, "Catan: Cities & Knights", null, 3, 4, 4, 90, 3m, 7m, AddOn: true);
        w.Bgg.Users["daisy"] = [Own((926, "Catan: Cities & Knights"))];
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);

        await w.Sync.RunDueAsync(5, Ct);

        Assert.True(Assert.Single(w.Games.All).AddOn);
    }

    [Fact]
    public async Task Stopping_the_app_while_a_collection_is_read_records_no_failure()
    {
        var w = new World();
        using var stopping = new CancellationTokenSource();
        w.Bgg.Breaks["bella"] = () =>
        {
            stopping.Cancel();
            return new TaskCanceledException();
        };
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);

        await Assert.ThrowsAsync<TaskCanceledException>(() => w.Sync.RunDueAsync(5, stopping.Token));

        var mine = Assert.Single(w.Collections.All);
        Assert.Equal((0, null), (mine.Attempts, mine.Problem));
    }

    [Fact]
    public async Task A_read_asked_for_with_no_username_is_refused()
    {
        var refused = await new World().Sync.RequestAsync(Daisy, Ct);

        Assert.Equal("no-bgg-username", refused.Refusal!.Code);
    }

    [Fact]
    public async Task A_read_asked_for_just_after_saving_a_first_username_is_queued()
    {
        var w = new World();
        w.Bgg.Users["daisy"] = [Want(Acquire)];
        w.Accounts.BggUsernames[Daisy] = "daisy";

        Assert.Equal(("daisy", "Queued"), ((await w.Sync.RequestAsync(Daisy, Ct)).Value!.BggUsername, (await w.Sync.GetStatusAsync(Daisy, Ct))!.State));
        await w.Sync.UsernameChangedAsync(Daisy, "daisy", Ct);
        await w.Sync.RunDueAsync(5, Ct);

        Assert.Equal(["Acquire"], await w.Club.WantToPlayOfAsync(Daisy, Ct));
    }

    [Fact]
    public async Task A_merge_moves_the_name_only_persons_collection_to_the_account_and_an_undo_puts_both_back()
    {
        var w = new World();
        var records = new Records();
        w.Bgg.Users["bella"] = [Own(Acquire), Want(Catan)];
        w.Bgg.Users["callum"] = [Own(Bohnanza)];
        await w.Sync.UsernameChangedAsync(Bella, "bella", Ct);
        await w.Sync.UsernameChangedAsync(Callum, "callum", Ct);
        await w.Sync.RunDueAsync(5, Ct);
        var move = new MoveMergedCollections(w.Collections, records, w.Clock);
        w.Accounts.BggUsernames[Callum] = "callum";
        var undo = new UndoMergedCollections(w.Collections, records, w.Accounts, w.Clock);

        // Bella (name-only) into Daisy (no collection): moved.
        await move.HandleAsync(new PeopleMerged(Bella, Daisy, Daisy, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        Assert.Null(await w.Sync.GetStatusAsync(Bella, Ct));
        Assert.Equal(["Catan"], await w.Club.WantToPlayOfAsync(Daisy, Ct));

        await undo.HandleAsync(new NameClaimUndone(Daisy, Bella, Callum), Ct);
        Assert.Null(await w.Sync.GetStatusAsync(Daisy, Ct));
        Assert.Equal(["Catan"], await w.Club.WantToPlayOfAsync(Bella, Ct));
        Assert.NotNull(records.All.Single().UndoneAt);

        // A clash: the account keeps its own; the other is kept in the record, and the undo brings it back.
        await move.HandleAsync(new PeopleMerged(Bella, Callum, Callum, GameKnights.SharedKernel.Events.Channel.SignedIn), Ct);
        Assert.Equal("callum", (await w.Sync.GetStatusAsync(Callum, Ct))!.BggUsername);
        Assert.Single(w.Collections.All.Single(c => c.PersonId == Callum).Entries, e => e.Owned);
        Assert.Contains("Acquire", records.All.Last().Payload, StringComparison.Ordinal);
        await undo.HandleAsync(new NameClaimUndone(Callum, Bella, Daisy), Ct);
        Assert.Equal("bella", (await w.Sync.GetStatusAsync(Bella, Ct))!.BggUsername);
        Assert.Equal("callum", (await w.Sync.GetStatusAsync(Callum, Ct))!.BggUsername);
    }
}