using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.Logging;

namespace GameKnights.Library.Application;

/// <summary>Driven port: members' collections and their sync state.</summary>
public interface IMemberCollectionRepository
{
    Task<MemberCollection?> GetAsync(PersonId person, CancellationToken ct);
    Task<IReadOnlyList<MemberCollection>> GetDueAsync(DateTimeOffset now, int take, CancellationToken ct);
    /// <summary>Every entry, owned or wanted, of every member with a BGG username.</summary>
    Task<IReadOnlyList<CollectionEntry>> GetEntriesAsync(CancellationToken ct);
    Task<IReadOnlyList<CollectionEntry>> GetEntriesForAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct);
    /// <summary>BGG ids in members' collections that have no game details cached yet.</summary>
    Task<IReadOnlyList<int>> GetMissingDetailsAsync(int take, CancellationToken ct);
    /// <summary>
    /// One page of the club's collection (owned BGG games and games not on BGG), filtered, counted and ordered by name in
    /// the store.
    /// </summary>
    Task<CollectionSlice> FindAsync(CollectionSearch q, CancellationToken ct);
    /// <summary>How many games of the club's collection these filters leave; its page and order don't count.</summary>
    Task<int> CountMatchingAsync(CollectionSearch q, CancellationToken ct);
    /// <summary>Every BGG mechanism the collection's games have, A to Z.</summary>
    Task<IReadOnlyList<string>> GetCollectionMechanismsAsync(CancellationToken ct);
    /// <summary>How a member's collection sync stands, their games counted in the store; null when they have none.</summary>
    Task<CollectionSyncDto?> GetStatusAsync(PersonId person, CancellationToken ct);
    /// <summary>The names of the games on a member's want-to-play list, in no order.</summary>
    Task<IReadOnlyList<string>> GetWantedNamesAsync(PersonId person, CancellationToken ct);
    /// <summary>
    /// One page of the games on members' want-to-play lists whose name holds <paramref name="name"/> (all with none), the
    /// most wanted first and then by name, counted and ordered in the store.
    /// </summary>
    Task<WantToPlaySlice> FindWantedAsync(string? name, int skip, int take, CancellationToken ct);
    /// <summary>Everyone who owns a game in the collection or added a game not on BGG.</summary>
    Task<IReadOnlyList<PersonId>> GetCollectionOwnersAsync(CancellationToken ct);
    /// <summary>Each member with a BGG username, and when their collection was last read.</summary>
    Task<IReadOnlyList<(PersonId Person, DateTimeOffset? LastSyncedAt)>> GetLinkedAsync(CancellationToken ct);
    void Add(MemberCollection collection);
    void Remove(MemberCollection collection);
    /// <summary>A change decided on what is stored now, one at a time: saved whole or not at all.</summary>
    Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

/// <summary>
/// The Collection's filters as the store runs them (board 21). Within each list a game matches any entry (none: no
/// filter); across them it matches all. Types: any of them, or Unclassified for a game with none.
/// </summary>
public sealed record CollectionSearch(
    string? Name, IReadOnlyList<WeightRange> Weights, bool MatchesNothing,
    IReadOnlyList<PersonId> Owners, IReadOnlyList<string> Mechanisms, IReadOnlyList<string> Types, bool Unclassified, int Skip, int Take,
    string Sort = GameSorts.ByName, IReadOnlyList<PersonId>? HostOrder = null, int? Players = null, int? MaxMinutes = null)
{
    /// <summary>A filter is on, so fewer games may match than the collection has.</summary>
    public bool Filters => Name is not null || MatchesNothing || FiltersByDetails;

    /// <summary>A filter or the order looks at more of a game than its name.</summary>
    public bool NeedsDetails => FiltersByDetails || Sort == GameSorts.ByHost;

    private bool FiltersByDetails =>
        Weights.Count > 0 || Owners.Count > 0 || Mechanisms.Count > 0 || Types.Count > 0 || Unclassified || Players is not null || MaxMinutes is not null;
}

/// <summary>
/// One complexity band's weights: Over and Below are exclusive, From and AtMost inclusive; a game with no details has
/// weight 0.
/// </summary>
public sealed record WeightRange(decimal? Over = null, decimal? From = null, decimal? Below = null, decimal? AtMost = null)
{
    public bool Holds(decimal w) => (Over is not { } o || w > o) && (From is not { } f || w >= f) && (Below is not { } b || w < b) && (AtMost is not { } m || w <= m);
}

/// <summary>A game in the collection: by BGG id, or, only for a game not on BGG, by its game id.</summary>
public sealed record CollectionKey(int? BggId, GameId? GameId);

/// <summary>A page of the games members want to play, by BGG id, and how many there are in all.</summary>
public sealed record WantToPlaySlice(IReadOnlyList<int> Page, int Total);

public sealed record CollectionSlice(IReadOnlyList<CollectionKey> Page, int Total, int Matching);

/// <summary>
/// Keeps members' BGG collections in the library (T236, T240). A sync is a queued job: the minute worker runs
/// the due ones under the one BGG lease, through the throttled BGG client, so BGG is never called while a
/// member waits. A 202 ("try again shortly"), 429 or failure is retried with a growing wait, then parked until
/// the next night; the last good read stays. Details for games not yet cached follow in batches.
/// </summary>
public sealed class SyncMemberCollections(
    IMemberCollectionRepository collections,
    IGameRepository games,
    IMemberCollectionImport bgg,
    IGameReference reference,
    ILease lease,
    IMyAccount accounts,
    TimeProvider clock,
    ILogger<SyncMemberCollections> log) : ISyncMemberCollections
{
    /// <summary>The BGG lease every BGG caller shares (RefreshGames holds the same one).</summary>
    public const string LeaseName = "bgg-refresh";

    /// <summary>At most this many games' details are fetched per run (20 to a BGG request).</summary>
    public const int DetailsPerRun = 40;

    public Task UsernameChangedAsync(PersonId person, string? bggUsername, CancellationToken ct) =>
        collections.InTurnAsync(() => ChangeUsernameInTurnAsync(person, bggUsername, ct), ct);

    private async Task<bool> ChangeUsernameInTurnAsync(PersonId person, string? bggUsername, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var mine = await collections.GetAsync(person, ct);
        if (string.IsNullOrWhiteSpace(bggUsername))
        {
            // A member who clears their username adds no games and is not counted (T236, T241).
            if (mine is not null)
            {
                collections.Remove(mine);
                await collections.SaveAsync(ct);
            }

            return true;
        }

        if (mine is null)
        {
            collections.Add(MemberCollection.Start(person, bggUsername, now));
        }
        else
        {
            mine.ChangeUsername(bggUsername, now);
        }

        await collections.SaveAsync(ct);
        return true;
    }

    public Task<Result<CollectionSyncDto>> RequestAsync(PersonId person, CancellationToken ct) =>
        collections.InTurnAsync(() => RequestInTurnAsync(person, ct), ct);

    private async Task<Result<CollectionSyncDto>> RequestInTurnAsync(PersonId person, CancellationToken ct)
    {
        var mine = await collections.GetAsync(person, ct);
        if (mine is null)
        {
            // Just after a first username is saved its collection is not recorded yet: the account has it already.
            if ((await accounts.GetAsync(person, ct))?.BggUsername is not { } own || string.IsNullOrWhiteSpace(own))
            {
                return Refuse.Invalid("no-bgg-username", "Set your BGG username on My account first.");
            }

            mine = MemberCollection.Start(person, own, clock.GetUtcNow());
            collections.Add(mine);
        }

        mine.Queue(clock.GetUtcNow());
        await collections.SaveAsync(ct);
        return Result<CollectionSyncDto>.Ok(mine.ToDto());
    }

    public Task<CollectionSyncDto?> GetStatusAsync(PersonId person, CancellationToken ct) => collections.GetStatusAsync(person, ct);

    public async Task<int> RunDueAsync(int batch, CancellationToken ct)
    {
        if (!await lease.TryAcquireAsync(LeaseName, TimeSpan.FromMinutes(2), ct))
        {
            return 0;
        }

        var ran = 0;
        foreach (var due in await collections.GetDueAsync(clock.GetUtcNow(), batch, ct))
        {
            var (person, username, dueAt) = (due.PersonId, due.BggUsername, due.DueAt);
            Action<MemberCollection> record;
            try
            {
                var items = await bgg.ReadAsync(username, ct);
                record = items is null ? c => c.UnknownUser(clock.GetUtcNow()) : c => c.Merge(items, clock.GetUtcNow());
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(e, "The BoardGameGeek collection of {Person} could not be read.", person.Value);
                // However the read went wrong (no answer in time, an answer that is not a collection), the ones behind it still go.
                record = c => c.Fail("BoardGameGeek didn't answer, or kept the request queued. Trying again shortly.", clock.GetUtcNow());
            }

            await collections.InTurnAsync(() => RecordReadAsync(person, username, dueAt, record, ct), ct);
            ran++;
        }

        await FetchMissingDetailsAsync(ct);
        return ran;
    }

    /// <summary>
    /// BGG is asked outside any turn, so a member may change or remove their username meanwhile: its answer is for the username
    /// that was read, and is dropped when that is no longer theirs. A read asked for meanwhile is still to do: BGG may have
    /// answered before what the member changed.
    /// </summary>
    private async Task<bool> RecordReadAsync(PersonId person, string username, DateTimeOffset dueAt, Action<MemberCollection> record, CancellationToken ct)
    {
        if (await collections.GetAsync(person, ct) is not { } mine || !string.Equals(mine.BggUsername, username, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var askedSince = mine.DueAt != dueAt;
        record(mine);
        if (askedSince)
        {
            mine.Queue(clock.GetUtcNow());
        }

        await collections.SaveAsync(ct);
        return true;
    }

    /// <summary>Details for games in members' collections not yet cached, a batch at a time, behind nominations and searches.</summary>
    private async Task FetchMissingDetailsAsync(CancellationToken ct)
    {
        var missing = await collections.GetMissingDetailsAsync(DetailsPerRun, ct);
        if (missing.Count == 0)
        {
            return;
        }

        IReadOnlyList<GameReferenceData> fetched;
        try
        {
            fetched = await reference.GetManyAsync(missing, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            log.LogWarning(e, "The details of {Count} games could not be read from BoardGameGeek.", missing.Count);
            return; // Listed with "details on the way"; the next run tries again.
        }

        var now = clock.GetUtcNow();
        foreach (var data in fetched.GroupBy(d => d.BggId).Select(g => g.First()))
        {
            if (await games.FindByBggIdAsync(data.BggId, ct) is null)
            {
                var game = Game.FromReference(data, now);
                games.Add(game);
                games.Outbox.Add(new GameUpdated(game.Id) { OccurredAt = now });
            }
        }

        await games.SaveAsync(ct);
    }
}

/// <summary>People's BggUsernameChanged (My account, T237) queues the member's collection sync.</summary>
public sealed class SyncOnBggUsernameChanged(ISyncMemberCollections sync) : IDomainEventHandler<BggUsernameChanged>
{
    public Task HandleAsync(BggUsernameChanged domainEvent, CancellationToken cancellationToken) =>
        sync.UsernameChangedAsync(domainEvent.PersonId, domainEvent.To, cancellationToken);
}

/// <summary>The club's collection (board 21) and the want-to-play counts (boards 7 and 22), read from synced collections.</summary>
public sealed class ClubCollection(IMemberCollectionRepository collections, IGameRepository games, IPeopleQueries people) : IClubCollection
{
    /// <summary>The complexities board 21 filters by: the four weight bands, then "Not rated".</summary>
    public static IReadOnlyList<string> Complexities { get; } = [.. WeightBands.All, WeightBands.NotRated];

    /// <summary>
    /// The filters, counts, order and paging run in the store (board 21); only the page's games are read in full, with
    /// their owners and want-to-play.
    /// </summary>
    public async Task<CollectionPageDto> GetPageAsync(CollectionFilter filter, bool includeMechanisms, bool includeOwners, CancellationToken ct)
    {
        var page = Math.Max(1, filter.Page);
        var sort = GameSorts.Parse(filter.Sort);
        IReadOnlyList<PersonId> everyone = sort == GameSorts.ByHost || includeOwners ? await collections.GetCollectionOwnersAsync(ct) : [];
        IReadOnlyList<PersonId>? hostOrder = null;
        if (sort == GameSorts.ByHost)
        {
            // By host: the store orders by each game's first owner in this order, everyone by name.
            var byName = await NamesAsync(everyone, ct);
            hostOrder = [.. everyone.OrderBy(p => byName.TryGetValue(p, out var n) ? n : "", StringComparer.OrdinalIgnoreCase)];
        }

        // A page size asked for (25 or 50, FR-101-6) replaces the page's own 24; a page past the end gives the last.
        var size = filter.Size ?? CollectionFilter.PageSize;
        var slice = await collections.FindAsync(
            Query(filter, (page - 1) * size, size) with { Sort = sort, HostOrder = hostOrder }, ct);
        if (filter.Size is not null && slice.Page.Count == 0 && page > 1)
        {
            page = Math.Max(1, (slice.Matching + size - 1) / size);
            if (slice.Matching > 0)
            {
                slice = await collections.FindAsync(Query(filter, (page - 1) * size, size) with { Sort = sort, HostOrder = hostOrder }, ct);
            }
        }

        var bggIds = slice.Page.Select(k => k.BggId).OfType<int>().ToList();
        var cached = (await games.GetByBggIdsAsync(bggIds, ct)).ToDictionary(g => g.BggId!.Value);
        var own = (await games.GetManyAsync(slice.Page.Select(k => k.GameId).OfType<GameId>().ToList(), ct)).ToDictionary(g => g.Id);
        var entries = bggIds.Count == 0 ? [] : await collections.GetEntriesForAsync(bggIds, ct);
        var names = await NamesAsync(entries.Select(e => e.PersonId).Concat(own.Values.Select(g => g.AddedBy).OfType<PersonId>()).Concat(everyone), ct);
        var wanted = entries.Where(e => e.WantToPlay).ToLookup(e => e.BggId);
        var owners = entries.Where(e => e.Owned).ToLookup(e => e.BggId);

        var shown = slice.Page.Select(k =>
        {
            if (k.BggId is { } id)
            {
                var game = cached.TryGetValue(id, out var c) ? c.ToDto() : null;
                return new CollectionGameDto(id, game?.Name ?? owners[id].Select(e => e.Name).Min(StringComparer.Ordinal) ?? "", game, Interest(owners[id], wanted[id], names), null);
            }

            var g = own[k.GameId!.Value];
            return new CollectionGameDto(null, g.Name, g.ToDto(), new ClubInterestDto([], []),
                g.AddedBy is { } by && names.TryGetValue(by, out var n) ? new PersonSummaryName(by, n) : null);
        }).ToList();

        var everyOwner = includeOwners
            ? everyone.Select(id => new PersonSummaryName(id, names.TryGetValue(id, out var n) ? n : "A member"))
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList()
            : null;
        return new CollectionPageDto(shown, slice.Total, slice.Matching, page, size,
            includeMechanisms ? await collections.GetCollectionMechanismsAsync(ct) : null, everyOwner);
    }

    public Task<int> CountMatchingAsync(CollectionFilter filter, CancellationToken ct) => collections.CountMatchingAsync(Query(filter, 0, 0), ct);

    /// <summary>
    /// The page's filters as the store runs them. A game matches any complexity band chosen; an unknown band matches
    /// nothing, so complexities chosen with none known match nothing.
    /// </summary>
    public static CollectionSearch Query(CollectionFilter f, int skip, int take)
    {
        var complexities = CollectionQuery.Values(f.Complexities);
        var weights = complexities.Select(RangeOf).OfType<WeightRange>().Distinct().ToList();
        var choices = GameTypes.NormaliseChoices(f.GameTypes);
        return new CollectionSearch(
            string.IsNullOrWhiteSpace(f.Name) ? null : f.Name.Trim(), weights, complexities.Count > 0 && weights.Count == 0,
            [.. (f.Owners ?? []).Distinct()], CollectionQuery.Values(f.Mechanisms),
            [.. choices.Where(c => c != GameTypes.Unclassified)], choices.Contains(GameTypes.Unclassified), skip, take,
            Players: f.Players, MaxMinutes: f.MaxMinutes);
    }

    private static WeightRange? RangeOf(string band) => band switch
    {
        WeightBands.NotRated => new(AtMost: 0m),
        WeightBands.Light => new(Over: 0m, Below: WeightBands.MediumFrom),
        WeightBands.Medium => new(From: WeightBands.MediumFrom, Below: WeightBands.HeavyFrom),
        WeightBands.Heavy => new(From: WeightBands.HeavyFrom, Below: WeightBands.VeryHeavyFrom),
        WeightBands.VeryHeavy => new(From: WeightBands.VeryHeavyFrom),
        _ => null,
    };

    public async Task<IReadOnlyDictionary<int, ClubInterestDto>> InterestAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
    {
        if (bggIds.Count == 0)
        {
            return new Dictionary<int, ClubInterestDto>();
        }

        var entries = await collections.GetEntriesForAsync(bggIds.Distinct().ToList(), ct);
        var names = await NamesAsync(entries.Select(e => e.PersonId), ct);
        var wanted = entries.Where(e => e.WantToPlay).ToLookup(e => e.BggId);
        return entries.GroupBy(e => e.BggId).ToDictionary(g => g.Key, g => Interest(g.Where(e => e.Owned), wanted[g.Key], names));
    }

    public async Task<WantToPlayPageDto> GetWantToPlayPageAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var name = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        page = Math.Max(1, page);
        var slice = await collections.FindWantedAsync(name, SkipTo(page, pageSize), pageSize, ct);
        if (slice.Page.Count == 0 && page > 1)
        {
            // A page past the end gives the last, as the collection's own pages do.
            page = Math.Max(1, (slice.Total + pageSize - 1) / pageSize);
            slice = await collections.FindWantedAsync(name, SkipTo(page, pageSize), pageSize, ct);
        }

        var cached = (await games.GetByBggIdsAsync(slice.Page, ct)).ToDictionary(g => g.BggId!.Value);
        var wanted = (slice.Page.Count == 0 ? [] : await collections.GetEntriesForAsync(slice.Page, ct)).Where(e => e.WantToPlay).ToLookup(e => e.BggId);
        var names = await NamesAsync(wanted.SelectMany(w => w).Select(e => e.PersonId), ct);
        return new WantToPlayPageDto(
            [.. slice.Page.Select(id =>
            {
                var game = cached.TryGetValue(id, out var c) ? c.ToDto() : null;
                return new WantToPlayGameDto(id, game?.Name ?? wanted[id].Select(e => e.Name).Min(StringComparer.Ordinal) ?? "", game, Named(wanted[id], names));
            })],
            slice.Total, page, pageSize);
    }

    /// <summary>Where a page starts; a page number too big to count to starts past the end.</summary>
    private static int SkipTo(int page, int size) => (int)Math.Min(int.MaxValue, ((long)page - 1) * size);

    public async Task<IReadOnlyList<string>> WantToPlayOfAsync(PersonId person, CancellationToken ct) =>
        [.. (await collections.GetWantedNamesAsync(person, ct)).Order(StringComparer.OrdinalIgnoreCase)];

    public async Task<MembersCollectionsDto> GetMembersCollectionsAsync(CancellationToken ct)
    {
        var linked = await collections.GetLinkedAsync(ct);
        var entries = await collections.GetEntriesAsync(ct);
        return new MembersCollectionsDto(
            linked.ToDictionary(l => l.Person, l => l.LastSyncedAt),
            [.. entries.Where(e => e.Owned || e.WantToPlay).Select(e => new MemberCollectionEntryDto(e.PersonId, e.BggId, e.Name, e.Owned, e.WantToPlay))]);
    }

    public async Task<string> GetCollectionsVersionAsync(CancellationToken ct) =>
        MembersCollectionsDto.VersionOf((await collections.GetLinkedAsync(ct)).ToDictionary(l => l.Person, l => l.LastSyncedAt));

    private static ClubInterestDto Interest(IEnumerable<CollectionEntry> owners, IEnumerable<CollectionEntry> wanted, IReadOnlyDictionary<PersonId, string> names) =>
        new(Named(owners, names), Named(wanted, names));

    private static List<PersonSummaryName> Named(IEnumerable<CollectionEntry> entries, IReadOnlyDictionary<PersonId, string> names) =>
        entries.Select(e => e.PersonId).Distinct()
            .Select(id => new PersonSummaryName(id, names.TryGetValue(id, out var n) ? n : "A member"))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();

    private async Task<IReadOnlyDictionary<PersonId, string>> NamesAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        (await people.GetManyAsync(ids.Distinct().ToList(), ct)).ToDictionary(p => p.Key, p => p.Value.DisplayName);
}

/// <summary>
/// People merged a name-only member into an account (FR-006a): the name-only person's BGG collection and want-to-play
/// move to the account. Where the account already has its own, the account's is kept and the other is not deleted
/// but kept in the merge record. The record keeps both as they stood, so <see cref="UndoMergedCollections"/> puts them back.
/// </summary>
public sealed class MoveMergedCollections(IMemberCollectionRepository collections, IMergeRecords<MemberCollection> records, TimeProvider clock)
    : IDomainEventHandler<PeopleMerged>
{
    public Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken) =>
        collections.InTurnAsync(() => MoveAsync(domainEvent, cancellationToken), cancellationToken);

    private async Task<bool> MoveAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        var from = await collections.GetAsync(domainEvent.From, cancellationToken);
        var to = await collections.GetAsync(domainEvent.To, cancellationToken);
        var kept = new MergedCollections(from?.ToSnapshot(), to?.ToSnapshot());
        records.Add(domainEvent.From, domainEvent.To, System.Text.Json.JsonSerializer.Serialize(kept, MergeJson.Options), clock.GetUtcNow());
        if (from is not null)
        {
            collections.Remove(from);
        }

        await collections.SaveAsync(cancellationToken);
        if (from is not null && to is null)
        {
            collections.Add(MemberCollection.FromSnapshot(kept.From!, domainEvent.To));
            await collections.SaveAsync(cancellationToken);
        }

        return true;
    }
}

/// <summary>
/// An organiser undid a claim: the name-only person's collection goes back as the merge record kept it, and the account has
/// the collection of the BGG username it has now. With no username it has none, but for one that came with another name still
/// merged into it.
/// </summary>
public sealed class UndoMergedCollections(IMemberCollectionRepository collections, IMergeRecords<MemberCollection> records, IMyAccount accounts, TimeProvider clock)
    : IDomainEventHandler<NameClaimUndone>
{
    public Task HandleAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken) =>
        collections.InTurnAsync(() => UndoAsync(domainEvent, cancellationToken), cancellationToken);

    private async Task<bool> UndoAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record)
        {
            return false;
        }

        var kept = System.Text.Json.JsonSerializer.Deserialize<MergedCollections>(record.Payload, MergeJson.Options) ?? new MergedCollections(null, null);
        var own = (await accounts.GetAsync(domainEvent.Account, cancellationToken))?.BggUsername?.Trim();
        var now = await collections.GetAsync(domainEvent.Account, cancellationToken);
        var stays = now is not null && (string.IsNullOrEmpty(own)
            ? !Same(now.BggUsername, kept.From?.BggUsername) && !Same(now.BggUsername, kept.To?.BggUsername)
            : Same(now.BggUsername, own));
        if (now is not null && !stays)
        {
            collections.Remove(now);
        }

        if (await collections.GetAsync(domainEvent.NameOnly, cancellationToken) is { } nameOnlys)
        {
            collections.Remove(nameOnlys);
        }

        record.UndoneAt = clock.GetUtcNow();
        await collections.SaveAsync(cancellationToken);
        if (kept.From is { } from)
        {
            collections.Add(MemberCollection.FromSnapshot(from, domainEvent.NameOnly));
        }

        if (!stays && !string.IsNullOrEmpty(own))
        {
            collections.Add(kept.To is { } to && Same(to.BggUsername, own)
                ? MemberCollection.FromSnapshot(to, domainEvent.Account)
                : MemberCollection.Start(domainEvent.Account, own, clock.GetUtcNow()));
        }
        else if (!stays && now is not null && await StillMergedAsync(domainEvent.Account, cancellationToken) is { } other)
        {
            // It kept this name's collection, so another merged name's was held in that merge's record.
            collections.Add(MemberCollection.FromSnapshot(other, domainEvent.Account));
        }

        await collections.SaveAsync(cancellationToken);
        return true;
    }

    /// <summary>The collection the latest name still merged into the account brought with it, if any did.</summary>
    private async Task<CollectionSnapshot?> StillMergedAsync(PersonId account, CancellationToken ct) =>
        (await records.GetMergedIntoAsync(account, ct))
            .Select(r => System.Text.Json.JsonSerializer.Deserialize<MergedCollections>(r.Payload, MergeJson.Options)?.From)
            .FirstOrDefault(from => from is not null);

    private static bool Same(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}

/// <summary>The two people's collections before a merge (null where one had none).</summary>
public sealed record MergedCollections(CollectionSnapshot? From, CollectionSnapshot? To);
