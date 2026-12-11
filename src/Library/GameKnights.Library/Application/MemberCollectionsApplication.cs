using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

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
    void Add(MemberCollection collection);
    void Remove(MemberCollection collection);
    Task SaveAsync(CancellationToken ct);
}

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
    TimeProvider clock) : ISyncMemberCollections
{
    /// <summary>The BGG lease every BGG caller shares (RefreshGames holds the same one).</summary>
    public const string LeaseName = "bgg-refresh";

    /// <summary>At most this many games' details are fetched per run (20 to a BGG request).</summary>
    public const int DetailsPerRun = 40;

    public async Task UsernameChangedAsync(PersonId person, string? bggUsername, CancellationToken ct)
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

            return;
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
    }

    public async Task<Result<CollectionSyncDto>> RequestAsync(PersonId person, CancellationToken ct)
    {
        var mine = await collections.GetAsync(person, ct);
        if (mine is null)
        {
            return Refuse.Invalid("no-bgg-username", "Set your BGG username on My account first.");
        }

        mine.Queue(clock.GetUtcNow());
        await collections.SaveAsync(ct);
        return Result<CollectionSyncDto>.Ok(mine.ToDto());
    }

    public async Task<CollectionSyncDto?> GetStatusAsync(PersonId person, CancellationToken ct) =>
        (await collections.GetAsync(person, ct))?.ToDto();

    public async Task<int> RunDueAsync(int batch, CancellationToken ct)
    {
        if (!await lease.TryAcquireAsync(LeaseName, TimeSpan.FromMinutes(2), ct))
        {
            return 0;
        }

        var ran = 0;
        foreach (var due in await collections.GetDueAsync(clock.GetUtcNow(), batch, ct))
        {
            try
            {
                var items = await bgg.ReadAsync(due.BggUsername, ct);
                if (items is null)
                {
                    due.UnknownUser(clock.GetUtcNow());
                }
                else
                {
                    due.Merge(items, clock.GetUtcNow());
                }
            }
            catch (HttpRequestException)
            {
                due.Fail("BoardGameGeek didn't answer, or kept the request queued. Trying again shortly.", clock.GetUtcNow());
            }

            await collections.SaveAsync(ct);
            ran++;
        }

        await FetchMissingDetailsAsync(ct);
        return ran;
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
        catch (HttpRequestException)
        {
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
    public const string NotRated = "Not rated";

    /// <summary>The complexity bands of board 21, from BGG's weight (1 to 5); a game with no weight is "Not rated".</summary>
    public static IReadOnlyList<string> Bands { get; } = ["Light", "Medium", "Heavy", "Very heavy", NotRated];

    public static string Band(decimal weight) => weight switch
    {
        <= 0m => NotRated,
        < 2.0m => "Light",
        < 3.0m => "Medium",
        < 4.0m => "Heavy",
        _ => "Very heavy",
    };

    public async Task<CollectionPageDto> GetPageAsync(CollectionFilter filter, CancellationToken ct)
    {
        var entries = await collections.GetEntriesAsync(ct);
        var owned = entries.Where(e => e.Owned).GroupBy(e => e.BggId).ToList();
        var cached = (await games.GetByBggIdsAsync(owned.Select(g => g.Key).ToList(), ct)).ToDictionary(g => g.BggId!.Value);
        var notOnBgg = await games.GetNotOnBggAsync(ct);
        var names = await NamesAsync(entries.Select(e => e.PersonId).Concat(notOnBgg.Where(g => g.AddedBy is not null).Select(g => g.AddedBy!.Value)), ct);
        var wanted = entries.Where(e => e.WantToPlay).ToLookup(e => e.BggId);

        var all = owned
            .Select(g =>
            {
                var game = cached.TryGetValue(g.Key, out var c) ? c.ToDto() : null;
                return new CollectionGameDto(g.Key, game?.Name ?? g.First().Name, game, Interest(g, wanted[g.Key], names), null);
            })
            .Concat(notOnBgg.Select(g => new CollectionGameDto(
                null, g.Name, g.ToDto(), new ClubInterestDto([], []), g.AddedBy is { } by && names.TryGetValue(by, out var n) ? new PersonSummaryName(by, n) : null)))
            .ToList();

        var matching = all.Where(g => Matches(g, filter)).OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var page = Math.Max(1, filter.Page);
        var owners = all.SelectMany(g => g.Interest.Owners.Concat(g.AddedBy is { } a ? [a] : []))
            .DistinctBy(p => p.Id).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var mechanisms = all.SelectMany(g => g.Game?.Mechanisms ?? []).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList();
        return new CollectionPageDto(
            matching.Skip((page - 1) * CollectionFilter.PageSize).Take(CollectionFilter.PageSize).ToList(),
            all.Count, matching.Count, page, owners, mechanisms);
    }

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

    public async Task<IReadOnlyList<string>> WantToPlayOfAsync(PersonId person, CancellationToken ct) =>
        (await collections.GetAsync(person, ct))?.Entries.Where(e => e.WantToPlay).Select(e => e.Name).Order(StringComparer.OrdinalIgnoreCase).ToList() ?? [];

    private static ClubInterestDto Interest(IEnumerable<CollectionEntry> owners, IEnumerable<CollectionEntry> wanted, IReadOnlyDictionary<PersonId, string> names) =>
        new(Named(owners, names), Named(wanted, names));

    private static List<PersonSummaryName> Named(IEnumerable<CollectionEntry> entries, IReadOnlyDictionary<PersonId, string> names) =>
        entries.Select(e => e.PersonId).Distinct()
            .Select(id => new PersonSummaryName(id, names.TryGetValue(id, out var n) ? n : "A member"))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();

    private async Task<IReadOnlyDictionary<PersonId, string>> NamesAsync(IEnumerable<PersonId> ids, CancellationToken ct) =>
        (await people.GetManyAsync(ids.Distinct().ToList(), ct)).ToDictionary(p => p.Key, p => p.Value.DisplayName);

    private static bool Matches(CollectionGameDto g, CollectionFilter f) =>
        (string.IsNullOrWhiteSpace(f.Name) || g.Name.Contains(f.Name.Trim(), StringComparison.OrdinalIgnoreCase))
        && (string.IsNullOrWhiteSpace(f.Complexity) || Band(g.Game?.Weight ?? 0m) == f.Complexity)
        && (f.Owner is not { } owner || g.Interest.Owners.Any(o => o.Id == owner) || g.AddedBy?.Id == owner)
        && (string.IsNullOrWhiteSpace(f.Mechanism) || (g.Game?.Mechanisms ?? []).Contains(f.Mechanism, StringComparer.OrdinalIgnoreCase))
        && GameTypes.Matches(g.Game?.GameTypes, f.GameTypes);
}

/// <summary>
/// People merged a name-only member into an account (FR-006a): the name-only person's BGG collection and want-to-play
/// move to the account. Where the account already has its own, the account's is kept and the other is not deleted
/// but kept in the merge record. The record keeps both as they stood, so <see cref="UndoMergedCollections"/> puts them back.
/// </summary>
public sealed class MoveMergedCollections(IMemberCollectionRepository collections, IMergeRecords<MemberCollection> records, TimeProvider clock)
    : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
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
    }
}

/// <summary>An organiser undid a claim: both people's collections go back exactly as the merge record kept them.</summary>
public sealed class UndoMergedCollections(IMemberCollectionRepository collections, IMergeRecords<MemberCollection> records, TimeProvider clock)
    : IDomainEventHandler<NameClaimUndone>
{
    public async Task HandleAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record)
        {
            return;
        }

        var kept = System.Text.Json.JsonSerializer.Deserialize<MergedCollections>(record.Payload, MergeJson.Options) ?? new MergedCollections(null, null);
        foreach (var person in new[] { domainEvent.NameOnly, domainEvent.Account })
        {
            if (await collections.GetAsync(person, cancellationToken) is { } now)
            {
                collections.Remove(now);
            }
        }

        record.UndoneAt = clock.GetUtcNow();
        await collections.SaveAsync(cancellationToken);
        if (kept.From is { } f)
        {
            collections.Add(MemberCollection.FromSnapshot(f, domainEvent.NameOnly));
        }

        if (kept.To is { } t)
        {
            collections.Add(MemberCollection.FromSnapshot(t, domainEvent.Account));
        }

        await collections.SaveAsync(cancellationToken);
    }
}

/// <summary>The two people's collections before a merge (null where one had none).</summary>
public sealed record MergedCollections(CollectionSnapshot? From, CollectionSnapshot? To);
