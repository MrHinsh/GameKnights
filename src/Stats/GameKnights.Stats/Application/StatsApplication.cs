using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Stats.Contracts;
using GameKnights.Stats.Domain;

namespace GameKnights.Stats.Application;

/// <summary>Driven port: where computed stats are kept, and which periods are out of date.</summary>
public interface IStatsStore
{
    /// <summary>"Every period": a change that may touch any year (people merged, or a merge undone).</summary>
    public const string EveryPeriod = "*";

    Task<ClubStatsView?> GetClubAsync(string period, CancellationToken ct);

    Task<MyStatsView?> GetMemberAsync(PersonId person, string period, CancellationToken ct);

    /// <summary>The years with stored club stats, newest first.</summary>
    Task<IReadOnlyList<int>> GetYearsAsync(CancellationToken ct);

    /// <summary>Has anything ever been computed?</summary>
    Task<bool> AnyAsync(CancellationToken ct);

    /// <summary>Replace a period's stats: the club's and each member's, all stamped with when.</summary>
    Task ReplaceAsync(string period, ClubStatsView club, IReadOnlyDictionary<PersonId, MyStatsView> members, DateTimeOffset at, CancellationToken ct);

    /// <summary>Remove a period that no longer has any night (its only nights cancelled).</summary>
    Task RemoveAsync(string period, CancellationToken ct);

    /// <summary>The periods stored today, "all" included.</summary>
    Task<IReadOnlyList<string>> GetPeriodsAsync(CancellationToken ct);

    /// <summary>Mark periods out of date; marking one already marked changes nothing.</summary>
    Task MarkStaleAsync(IEnumerable<string> periods, DateTimeOffset at, CancellationToken ct);

    /// <summary>The periods marked out of date, with when each was marked.</summary>
    Task<IReadOnlyList<(string Period, DateTimeOffset MarkedAt)>> GetStaleAsync(CancellationToken ct);

    /// <summary>One member's My collection stats for a period (T253).</summary>
    Task<MyCollectionStatsView?> GetCollectionAsync(PersonId person, string period, CancellationToken ct);

    /// <summary>Replace a period's My collection stats for every linked member.</summary>
    Task ReplaceCollectionsAsync(string period, IReadOnlyDictionary<PersonId, MyCollectionStatsView> members, DateTimeOffset at, CancellationToken ct);

    /// <summary>The members' collections' stamp the My collection stats were last computed from (null: never).</summary>
    Task<string?> GetCollectionsVersionAsync(CancellationToken ct);

    Task SetCollectionsVersionAsync(string version, CancellationToken ct);

    /// <summary>The build of the stats code the stored stats were computed by (null: never stamped).</summary>
    Task<string?> GetCodeVersionAsync(CancellationToken ct);

    Task SetCodeVersionAsync(string version, CancellationToken ct);

    /// <summary>Clear marks made no later than read: a mark made while recomputing stays for the next run.</summary>
    Task ClearStaleAsync(IReadOnlyList<(string Period, DateTimeOffset MarkedAt)> read, CancellationToken ct);
}

/// <summary>
/// Reads the club's history from the capabilities that hold it, through their Contracts only: the nights
/// (GameNights), their published tables (Seating), offers and ballots (Selection), games' names and weights
/// (Library) and people's names (People). A night counts when it is not cancelled and has published tables.
/// </summary>
public sealed class ReadClubHistory(
    IGameNightQueries nights, ISeatingQueries seating, ISelectionQueries selection, IGameQueries games, IPeopleQueries people)
{
    public async Task<ClubHistory> ReadAsync(CancellationToken ct)
    {
        var all = (await nights.GetPastAsync(ct)).Concat(await nights.GetUpcomingAsync(ct))
            .Where(n => n.Status != GameNightStatusDto.Cancelled)
            .DistinctBy(n => n.Id)
            .OrderBy(n => n.Date)
            .ToList();

        var published = await seating.GetPublishedAsync(all.Select(n => n.Id).ToList(), ct);
        var played = all.Where(n => published.TryGetValue(n.Id, out var t) && t.Count > 0).ToList();
        var ids = played.Select(n => n.Id).ToList();
        var registrations = await nights.GetRegistrationsAsync(ids, ct);
        var offered = await selection.GetOfferedGamesAsync(ids, ct);
        var ballots = await selection.GetBallotsAsync(ids, ct);
        var held = new List<HeldNight>();
        foreach (var n in played)
        {
            var tables = published[n.Id];
            var signedUp = registrations[n.Id].Select(r => r.PersonId).ToList();
            var offers = offered[n.Id].SelectMany(o => o.Hosts.Select(x => new Offer(o.GameId, x.Host))).ToList();
            // A host's untouched default ballot is not a vote (FR-016a), and any game is no wish for a game (#113, FR-021).
            var votes = ballots[n.Id].Where(b => !b.IsDefault && b.Ranks.Count > 0)
                .Select(b => new Vote(b.PersonId, b.Places ?? b.Ranks)).ToList();
            held.Add(new HeldNight(n.Id, n.Date, [.. tables.Select(t => new PlayedTable(t.GameId, t.Host, t.Seats))], signedUp, offers, votes));
        }

        var gameIds = held.SelectMany(n => n.Tables.Select(t => t.Game).Concat(n.Offers.Select(o => o.Game)).Concat(n.Votes.SelectMany(v => v.Games)))
            .Distinct().ToList();
        var facts = (await games.GetManyAsync(gameIds, ct)).ToDictionary(g => g.Key, g => new GameFacts(g.Value.Name, g.Value.Weight, g.Value.BggId));
        var personIds = held.SelectMany(n => n.SignedUp.Concat(n.Tables.SelectMany(t => t.Players)).Concat(n.Offers.Select(o => o.Host)).Concat(n.Votes.Select(v => v.Person)))
            .Distinct().ToList();
        var names = (await people.GetManyAsync(personIds, ct)).ToDictionary(p => p.Key, p => p.Value.DisplayName);
        return new ClubHistory(held, facts, names);
    }
}

/// <summary>
/// Reads the members' BGG collections from Library (T236, T240) for the My collection tab, with the names of the
/// people who want each game.
/// </summary>
public sealed class ReadClubCollections(IClubCollection collections, IPeopleQueries people)
{
    public Task<string> VersionAsync(CancellationToken ct) => collections.GetCollectionsVersionAsync(ct);

    public async Task<ClubCollections> ReadAsync(CancellationToken ct)
    {
        var all = await collections.GetMembersCollectionsAsync(ct);
        var owned = all.Linked.Keys.ToDictionary(
            p => p,
            p => (IReadOnlyList<OwnedGame>)[.. all.Entries.Where(e => e.Person == p && e.Owned).Select(e => new OwnedGame(e.BggId, e.Name))]);
        var wanted = all.Entries.Where(e => e.WantToPlay).GroupBy(e => e.BggId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PersonId>)[.. g.Select(e => e.Person).Distinct()]);
        var ids = wanted.Values.SelectMany(p => p).Distinct().ToList();
        var names = ids.Count == 0 ? new Dictionary<PersonId, string>() : (await people.GetManyAsync(ids, ct)).ToDictionary(p => p.Key, p => p.Value.DisplayName);
        return new ClubCollections(owned, wanted, names, all.Version);
    }
}

/// <summary>
/// Computes and stores the stats (decided 2026-12-11: stored, never computed per visit). Each period marked out of
/// date is recomputed once from the whole history; a finished year is recomputed only when a change touched it. The
/// My collection stats are recomputed with them, and for every period when the members' collections were read again.
/// </summary>
public sealed class RecomputeStats(ReadClubHistory history, ReadClubCollections collections, IStatsStore store, TimeProvider clock) : IRecomputeStats
{
    public async Task<int> RecomputeStaleAsync(CancellationToken ct)
    {
        if (!await store.AnyAsync(ct))
        {
            var count = await RecomputeAllAsync(ct);
            await store.ClearStaleAsync(await store.GetStaleAsync(ct), ct);
            return count;
        }

        // A new build of the stats code (a changed calculation) recomputes every period once, so a deploy never
        // leaves stats computed the old way until the data next changes.
        var codeChanged = await store.GetCodeVersionAsync(ct) != CodeVersion;
        if (codeChanged)
        {
            await store.MarkStaleAsync([IStatsStore.EveryPeriod], clock.GetUtcNow(), ct);
        }

        var stale = await store.GetStaleAsync(ct);
        // A cheap stamp (one row per linked member) says whether any collection was read again.
        var collectionsChanged = await collections.VersionAsync(ct) != await store.GetCollectionsVersionAsync(ct);
        if (stale.Count == 0 && !collectionsChanged)
        {
            return 0;
        }

        var h = await history.ReadAsync(ct);
        var cols = await collections.ReadAsync(ct);
        var every = Every(h, await store.GetPeriodsAsync(ct));
        var periods = stale.Count == 0
            ? []
            : stale.Any(s => s.Period == IStatsStore.EveryPeriod)
                ? every
                : stale.Select(s => s.Period).Append(StatsPeriod.AllTime).Distinct().ToList();
        await ComputeAsync(h, cols, periods, ct);
        if (collectionsChanged)
        {
            foreach (var period in every.Except(periods))
            {
                await ComputeCollectionsAsync(h, cols, period, clock.GetUtcNow(), ct);
            }

            await store.SetCollectionsVersionAsync(cols.Version, ct);
        }

        await store.ClearStaleAsync(stale, ct);
        if (codeChanged)
        {
            await store.SetCodeVersionAsync(CodeVersion, ct);
        }

        return periods.Count;
    }

    public async Task<int> RecomputeAllAsync(CancellationToken ct)
    {
        var h = await history.ReadAsync(ct);
        var cols = await collections.ReadAsync(ct);
        var periods = Every(h, await store.GetPeriodsAsync(ct));
        await ComputeAsync(h, cols, periods, ct);
        await store.SetCollectionsVersionAsync(cols.Version, ct);
        await store.SetCodeVersionAsync(CodeVersion, ct);
        return periods.Count;
    }

    /// <summary>The build of the stats code: its informational version (version and commit), stamped on what it computed.</summary>
    internal static readonly string CodeVersion =
        typeof(RecomputeStats).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            is [System.Reflection.AssemblyInformationalVersionAttribute v, ..] ? v.InformationalVersion : "";

    private static int? YearOf(string period) =>
        period == StatsPeriod.AllTime ? null : int.Parse(period, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Each linked member's My collection stats for one period, written apart from the club's so no write is long.</summary>
    private async Task ComputeCollectionsAsync(ClubHistory h, ClubCollections cols, string period, DateTimeOffset at, CancellationToken ct)
    {
        var year = YearOf(period);
        if (year is { } y && !h.Years.Contains(y))
        {
            return;
        }

        await store.ReplaceCollectionsAsync(period, cols.Owned.Keys.ToDictionary(p => p, p => StatsCalculator.Collection(h, cols, p, year)), at, ct);
    }

    /// <summary>Every year with nights, all time, and any stored year that has lost its nights.</summary>
    private static List<string> Every(ClubHistory h, IReadOnlyList<string> stored) =>
        [.. h.Years.Select(y => StatsPeriod.Of(y)).Append(StatsPeriod.AllTime).Concat(stored).Distinct()];

    private async Task ComputeAsync(ClubHistory h, ClubCollections cols, IReadOnlyList<string> periods, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        foreach (var period in periods)
        {
            var year = YearOf(period);
            if (year is { } y && !h.Years.Contains(y))
            {
                await store.RemoveAsync(period, ct);
                continue;
            }

            var club = StatsCalculator.Club(h, year);
            var members = StatsCalculator.WithWeightPercentiles(StatsCalculator.PeopleIn(h, year)
                .ToDictionary(p => p, p => StatsCalculator.Member(h, p, year, club.Picks.FirstPct)));
            await store.ReplaceAsync(period, club, members, at, ct);
            await ComputeCollectionsAsync(h, cols, period, at, ct);
        }
    }
}

/// <summary>The stored stats as read: never computed here. When they were updated is given in the club's time zone.</summary>
public sealed class StatsQueries(IStatsStore store, IMembershipQueries membership, ISyncMemberCollections collections) : IStatsQueries
{
    public async Task<MyCollectionStatsView> GetMyCollectionAsync(PersonId person, string? period, CancellationToken ct)
    {
        var years = await store.GetYearsAsync(ct);
        var chosen = period ?? Default(years);
        // No BGG username: nothing to show but the empty state (board 34).
        if (await collections.GetStatusAsync(person, ct) is null)
        {
            return MyCollectionStatsView.Empty(chosen) with { Years = years, Ready = true, NoBggUsername = true };
        }

        return await store.GetCollectionAsync(person, chosen, ct) is { } mine
            ? mine with { Years = years, Ready = true, NoBggUsername = false, UpdatedAt = await ClubTimeAsync(mine.UpdatedAt, ct) }
            : MyCollectionStatsView.Empty(chosen) with { Years = years };
    }

    public async Task<ClubStatsView> GetClubAsync(string? period, CancellationToken ct)
    {
        var years = await store.GetYearsAsync(ct);
        var chosen = period ?? Default(years);
        var club = await store.GetClubAsync(chosen, ct);
        return club is null
            ? ClubStatsView.Empty(chosen) with { Years = years }
            : club with { Years = years, Ready = true, UpdatedAt = await ClubTimeAsync(club.UpdatedAt, ct) };
    }

    public async Task<MyStatsView> GetMineAsync(PersonId person, string? period, CancellationToken ct)
    {
        var years = await store.GetYearsAsync(ct);
        var chosen = period ?? Default(years);
        if (await store.GetMemberAsync(person, chosen, ct) is { } mine)
        {
            return mine with { Years = years, Ready = true, UpdatedAt = await ClubTimeAsync(mine.UpdatedAt, ct) };
        }

        // Nothing for this member in the period: zeros, once the period itself has been computed.
        return await store.GetClubAsync(chosen, ct) is { } club
            ? MyStatsView.Empty(chosen) with { Years = years, Ready = true, UpdatedAt = await ClubTimeAsync(club.UpdatedAt, ct), ClubFirstChoicePct = club.Picks.FirstPct }
            : MyStatsView.Empty(chosen) with { Years = years };
    }

    private async Task<DateTimeOffset?> ClubTimeAsync(DateTimeOffset? at, CancellationToken ct)
    {
        if (at is not { } when)
        {
            return null;
        }

        try
        {
            return TimeZoneInfo.ConvertTime(when, TimeZoneInfo.FindSystemTimeZoneById((await membership.GetClubSettingsAsync(ct)).TimeZone));
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            return when;
        }
    }

    /// <summary>With no year asked for: the newest year with stats, else all time.</summary>
    private static string Default(IReadOnlyList<int> years) => years.Count > 0 ? StatsPeriod.Of(years[0]) : StatsPeriod.AllTime;
}

/// <summary>
/// Marks the stats a change touches as out of date, for the workers to recompute in the background: tables
/// published or republished, a night imported (past nights and their tables), a night cancelled, restored or
/// moved, people merged or a merge undone. A night's change touches its year and all time; a merge touches every period.
/// </summary>
public sealed class MarkStatsStale(IStatsStore store, IGameNightQueries nights, TimeProvider clock)
    : IDomainEventHandler<TablesPublished>,
      IDomainEventHandler<PastNightRecorded>,
      IDomainEventHandler<PastTablesRecorded>,
      IDomainEventHandler<PastSelectionRecorded>,
      IDomainEventHandler<GameNightCancelled>,
      IDomainEventHandler<GameNightRestored>,
      IDomainEventHandler<GameNightMoved>,
      IDomainEventHandler<PeopleMerged>,
      IDomainEventHandler<NameClaimUndone>
{
    public Task HandleAsync(TablesPublished domainEvent, CancellationToken cancellationToken) => NightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PastNightRecorded domainEvent, CancellationToken cancellationToken) =>
        MarkAsync([StatsPeriod.Of(domainEvent.Date.Year)], cancellationToken);

    public Task HandleAsync(PastTablesRecorded domainEvent, CancellationToken cancellationToken) => NightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PastSelectionRecorded domainEvent, CancellationToken cancellationToken) => NightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightCancelled domainEvent,CancellationToken cancellationToken) => NightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightRestored domainEvent, CancellationToken cancellationToken) => NightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightMoved domainEvent, CancellationToken cancellationToken) =>
        MarkAsync([StatsPeriod.Of(domainEvent.From.Year), StatsPeriod.Of(domainEvent.To.Year)], cancellationToken);

    public Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken) => MarkAsync([IStatsStore.EveryPeriod], cancellationToken);

    public Task HandleAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken) => MarkAsync([IStatsStore.EveryPeriod], cancellationToken);

    private async Task NightAsync(GameNightId id, CancellationToken ct)
    {
        var night = await nights.GetAsync(id, ct);
        await MarkAsync(night is null ? [IStatsStore.EveryPeriod] : [StatsPeriod.Of(night.Date.Year)], ct);
    }

    private Task MarkAsync(IEnumerable<string> periods, CancellationToken ct) =>
        store.MarkStaleAsync(periods.Append(StatsPeriod.AllTime), clock.GetUtcNow(), ct);
}
