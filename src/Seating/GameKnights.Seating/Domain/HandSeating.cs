using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Seating.Domain;

/// <summary>
/// By hand: the organiser seats, moves and unseats people and changes tables; each game that runs gets
/// a table with its host at it, a host sits at their own table, a person holds at most one seat, and no
/// table exceeds its maximum. Publishing warns about anyone unseated and any table short of its
/// minimum, and never blocks (FR-024, FR-025, FR-027). Strategies only propose a draft; every change
/// after that is by hand.
/// </summary>
internal static class HandSeating
{
    /// <summary>
    /// One table per game that runs, in order. Seats at a table whose game and host still run are
    /// kept; everyone else returns to the unseated list.
    /// </summary>
    public static IReadOnlyList<TableDto> LayOut(IReadOnlyList<TableGameDto> games, IReadOnlyList<TableDto> draft)
    {
        var tables = new List<TableDto>();
        var hosts = games.Select(g => g.Host).ToHashSet();
        for (var i = 0; i < games.Count; i++)
        {
            var g = games[i];
            var kept = draft.FirstOrDefault(t => t.GameId == g.GameId && t.Host == g.Host);
            var seats = new List<PersonId> { g.Host };
            if (kept is not null)
            {
                seats.AddRange(kept.Seats.Where(p => p != g.Host && !hosts.Contains(p)));
            }

            tables.Add(new TableDto(i + 1, g.GameId, g.Host, g.MinPlayers, g.MaxPlayers, seats.Take(Math.Max(g.MaxPlayers, 1)).ToList()));
        }

        return tables;
    }

    /// <summary>Seat a person at a table, moving them if they already sit elsewhere.</summary>
    public static Result<IReadOnlyList<TableDto>> Seat(IReadOnlyList<TableDto> draft, PersonId person, int tableNo)
    {
        var table = draft.FirstOrDefault(t => t.TableNo == tableNo);
        if (table is null)
        {
            return Refuse.NotFound("table-not-found", $"There is no table {tableNo}.");
        }

        var current = TableOf(draft, person);
        if (current == table)
        {
            return Result<IReadOnlyList<TableDto>>.Ok(draft);
        }

        if (current is not null && current.Host == person)
        {
            return HostStays;
        }

        if (table.Seats.Count >= table.MaxPlayers)
        {
            return Refuse.Conflict("table-full", $"Table {tableNo} is full ({table.MaxPlayers} players).");
        }

        return Result<IReadOnlyList<TableDto>>.Ok(draft.Select(t =>
            t == table ? t with { Seats = [.. t.Seats, person] }
            : t == current ? t with { Seats = t.Seats.Where(p => p != person).ToList() }
            : t).ToList());
    }

    public static Result<IReadOnlyList<TableDto>> Unseat(IReadOnlyList<TableDto> draft, PersonId person)
    {
        var current = TableOf(draft, person);
        if (current is null)
        {
            return Result<IReadOnlyList<TableDto>>.Ok(draft);
        }

        if (current.Host == person)
        {
            return HostStays;
        }

        return Result<IReadOnlyList<TableDto>>.Ok(draft.Select(t => t == current ? t with { Seats = t.Seats.Where(p => p != person).ToList() } : t).ToList());
    }

    /// <summary>Organiser override: change a table's host and player limits (FR-027).</summary>
    public static Result<IReadOnlyList<TableDto>> OverrideTable(IReadOnlyList<TableDto> draft, int tableNo, PersonId? newHost, int minPlayers, int maxPlayers)
    {
        var table = draft.FirstOrDefault(t => t.TableNo == tableNo);
        if (table is null)
        {
            return Refuse.NotFound("table-not-found", $"There is no table {tableNo}.");
        }

        var host = newHost ?? table.Host;

        if (minPlayers < 1 || maxPlayers < minPlayers)
        {
            return Refuse.Invalid("players-invalid", "Minimum players must be at least 1 and no more than the maximum.");
        }

        if (draft.Any(t => t != table && t.Host == host))
        {
            return Refuse.Conflict("host-stays", "That person already hosts another table.");
        }

        var current = TableOf(draft, host);
        var seatedAfter = table.Seats.Count + (current == table ? 0 : 1);
        if (seatedAfter > maxPlayers)
        {
            return Refuse.Conflict("too-many-seated", $"Table {tableNo} already has {table.Seats.Count} seated; move someone first.");
        }

        return Result<IReadOnlyList<TableDto>>.Ok(draft.Select(t =>
            t == table ? t with { Host = host, MinPlayers = minPlayers, MaxPlayers = maxPlayers, Seats = current == table ? t.Seats : [.. t.Seats, host] }
            : t == current ? t with { Seats = t.Seats.Where(p => p != host).ToList() }
            : t).ToList());
    }

    private static TableDto? TableOf(IReadOnlyList<TableDto> draft, PersonId person) => draft.FirstOrDefault(t => t.Seats.Contains(person));

    private static Refusal HostStays => Refuse.Conflict("host-stays", "A host sits at their own table. Change the table's host first.");

    /// <summary>
    /// The changes by hand since a method's draft was used (T254): each person seated at a different game and host,
    /// seated who was not, or unseated who was. Hosts count only when they move to another table.
    /// </summary>
    public static int ChangesFrom(IReadOnlyList<TableDto> used, IReadOnlyList<TableDto> now)
    {
        static Dictionary<PersonId, (GameId, PersonId)> Where(IReadOnlyList<TableDto> tables) =>
            tables.SelectMany(t => t.Seats.Distinct().Select(p => (p, Key: (t.GameId, t.Host)))).GroupBy(x => x.p).ToDictionary(g => g.Key, g => g.First().Key);

        var before = Where(used);
        var after = Where(now);
        return before.Keys.Union(after.Keys).Count(p =>
            !before.TryGetValue(p, out var b) || !after.TryGetValue(p, out var a) || a != b);
    }

    public static SeatingReview Review(IReadOnlyList<TableDto> draft, IReadOnlyList<PersonId> participants)
    {
        var seated = draft.SelectMany(t => t.Seats).ToHashSet();
        return new SeatingReview(
            participants.Where(p => !seated.Contains(p)).Distinct().ToList(),
            draft.Where(t => t.Seats.Count < t.MinPlayers).Select(t => t.TableNo).ToList());
    }

    /// <summary>Who to tell: everyone seated the first time, else only those it seats, moves, gives another game or leaves without the seat they had.</summary>
    public static SeatingPublication Publish(IReadOnlyList<TableDto> draft, IReadOnlyList<TableDto>? published, IReadOnlyList<PersonId> participants)
    {
        var before = published is null ? [] : Seats(published);
        var after = Seats(draft);
        var changed = after.Keys.Concat(before.Keys).Distinct()
            .Where(p => !before.TryGetValue(p, out var b) || !after.TryGetValue(p, out var a) || a != b)
            .ToList();
        return new SeatingPublication(published is null, changed, Review(draft, participants));
    }

    private static Dictionary<PersonId, (int TableNo, GameId GameId)> Seats(IEnumerable<TableDto> tables) =>
        tables.SelectMany(t => t.Seats.Select(p => (p, t))).ToDictionary(x => x.p, x => (x.t.TableNo, x.t.GameId));
}