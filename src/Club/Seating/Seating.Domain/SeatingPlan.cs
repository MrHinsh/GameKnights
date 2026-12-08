using BoardGameClub.SharedKernel;

namespace BoardGameClub.Seating.Domain;

/// <summary>A game that runs, as Seating needs it to lay out a table.</summary>
public sealed record TableGame(GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers);

/// <summary>One table: a game, its host and the people seated (data-model.md Table).</summary>
public sealed class Table
{
    private readonly List<PersonId> _seats;

    public Table(int tableNo, GameId gameId, PersonId host, int minPlayers, int maxPlayers, IEnumerable<PersonId>? seats = null)
    {
        TableNo = tableNo;
        GameId = gameId;
        Host = host;
        MinPlayers = minPlayers;
        MaxPlayers = maxPlayers;
        _seats = seats?.ToList() ?? [host];
    }

    public int TableNo { get; }
    public GameId GameId { get; }
    public PersonId Host { get; private set; }
    public int MinPlayers { get; private set; }
    public int MaxPlayers { get; private set; }
    public IReadOnlyList<PersonId> Seats => _seats;
    public bool IsFull => _seats.Count >= MaxPlayers;
    public bool BelowMinimum => _seats.Count < MinPlayers;

    internal void Add(PersonId person) => _seats.Add(person);

    internal void Remove(PersonId person) => _seats.Remove(person);

    /// <summary>Put another person in this person's seat, keeping its place; null frees the seat.</summary>
    internal void Replace(PersonId person, PersonId? with)
    {
        var i = _seats.IndexOf(person);
        if (with is { } p)
        {
            _seats[i] = p;
        }
        else
        {
            _seats.RemoveAt(i);
        }
    }

    internal void Change(PersonId host, int min, int max)
    {
        Host = host;
        MinPlayers = min;
        MaxPlayers = max;
    }

    internal Table Copy() => new(TableNo, GameId, Host, MinPlayers, MaxPlayers, _seats);
}

/// <summary>What publishing would warn about; it never blocks (FR-025).</summary>
public sealed record SeatingWarnings(IReadOnlyList<PersonId> Unseated, IReadOnlyList<int> TablesBelowMinimum)
{
    public bool Any => Unseated.Count > 0 || TablesBelowMinimum.Count > 0;
}

/// <summary>The outcome of Publish: who to tell (everyone seated the first time, else only changes).</summary>
public sealed record Publication(bool First, IReadOnlyList<PersonId> Changed, SeatingWarnings Warnings);

/// <summary>
/// One game night's tables: a draft the organiser edits and, once they click Publish, a published copy
/// members see. Hosts sit at their own table; a person holds at most one seat; no table exceeds its
/// maximum. Edits after publishing stay in the draft until Publish is clicked again (FR-024).
/// </summary>
public sealed class SeatingPlan
{
    private List<Table> _draft = [];
    private List<Table>? _published;

    private SeatingPlan()
    {
    }

    public Guid Id { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public IReadOnlyList<Table> Draft => _draft;
    public IReadOnlyList<Table>? Published => _published;
    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>The draft differs from what members see.</summary>
    public bool HasUnpublishedChanges => _published is null || Signature(_draft) != Signature(_published);

    private static string Signature(IEnumerable<Table> tables) =>
        string.Join(";", tables.Select(t => $"{t.TableNo},{t.GameId},{t.Host},{t.MinPlayers},{t.MaxPlayers}:{string.Join(",", t.Seats)}"));

    public static SeatingPlan Start(GameNightId night) => new() { Id = Guid.NewGuid(), GameNightId = night };

    /// <summary>Restore a stored plan (adapters only).</summary>
    public static SeatingPlan Restore(Guid id, GameNightId night, IEnumerable<Table> draft, IEnumerable<Table>? published, DateTimeOffset? publishedAt) =>
        new() { Id = id, GameNightId = night, _draft = draft.ToList(), _published = published?.ToList(), PublishedAt = publishedAt };

    /// <summary>
    /// Lay out one table per game that runs, in order. Seats at a table whose game and host still run
    /// are kept; everyone else returns to the unseated list.
    /// </summary>
    public void SetGames(IReadOnlyList<TableGame> games)
    {
        var tables = new List<Table>();
        var hosts = games.Select(g => g.Host).ToHashSet();
        for (var i = 0; i < games.Count; i++)
        {
            var g = games[i];
            var kept = _draft.FirstOrDefault(t => t.GameId == g.GameId && t.Host == g.Host);
            var seats = new List<PersonId> { g.Host };
            if (kept is not null)
            {
                seats.AddRange(kept.Seats.Where(p => p != g.Host && !hosts.Contains(p)));
            }

            tables.Add(new Table(i + 1, g.GameId, g.Host, g.MinPlayers, g.MaxPlayers, seats.Take(Math.Max(g.MaxPlayers, 1))));
        }

        _draft = tables;
    }

    public bool IsSameGames(IReadOnlyList<TableGame> games) =>
        games.Count == _draft.Count && games.Zip(_draft).All(x => x.First.GameId == x.Second.GameId && x.First.Host == x.Second.Host);

    public Table? TableOf(PersonId person) => _draft.FirstOrDefault(t => t.Seats.Contains(person));

    /// <summary>Seat a person at a table, moving them if they already sit elsewhere.</summary>
    public Refusal? Seat(PersonId person, int tableNo)
    {
        var table = _draft.FirstOrDefault(t => t.TableNo == tableNo);
        if (table is null)
        {
            return Refuse.NotFound("table-not-found", $"There is no table {tableNo}.");
        }

        var current = TableOf(person);
        if (current == table)
        {
            return null;
        }

        if (current is not null && current.Host == person)
        {
            return Refuse.Conflict("host-stays", "A host sits at their own table. Change the table's host first.");
        }

        if (table.IsFull)
        {
            return Refuse.Conflict("table-full", $"Table {tableNo} is full ({table.MaxPlayers} players).");
        }

        current?.Remove(person);
        table.Add(person);
        return null;
    }

    public Refusal? Unseat(PersonId person)
    {
        var current = TableOf(person);
        if (current is null)
        {
            return null;
        }

        if (current.Host == person)
        {
            return Refuse.Conflict("host-stays", "A host sits at their own table. Change the table's host first.");
        }

        current.Remove(person);
        return null;
    }

    /// <summary>Organiser override: change a table's host and player limits (FR-027).</summary>
    public Refusal? OverrideTable(int tableNo, PersonId host, int minPlayers, int maxPlayers)
    {
        var table = _draft.FirstOrDefault(t => t.TableNo == tableNo);
        if (table is null)
        {
            return Refuse.NotFound("table-not-found", $"There is no table {tableNo}.");
        }

        if (minPlayers < 1 || maxPlayers < minPlayers)
        {
            return Refuse.Invalid("players-invalid", "Minimum players must be at least 1 and no more than the maximum.");
        }

        var hostsElsewhere = _draft.Any(t => t != table && t.Host == host);
        if (hostsElsewhere)
        {
            return Refuse.Conflict("host-stays", "That person already hosts another table.");
        }

        var current = TableOf(host);
        var seatedAfter = table.Seats.Count + (current == table ? 0 : 1);
        if (seatedAfter > maxPlayers)
        {
            return Refuse.Conflict("too-many-seated", $"Table {tableNo} already has {table.Seats.Count} seated; move someone first.");
        }

        if (current != table)
        {
            current?.Remove(host);
            table.Add(host);
        }

        table.Change(host, minPlayers, maxPlayers);
        return null;
    }

    /// <summary>Participants with no seat, in the order given.</summary>
    public IReadOnlyList<PersonId> Unseated(IEnumerable<PersonId> participants)
    {
        var seated = Seats(_draft);
        return participants.Where(p => !seated.ContainsKey(p)).Distinct().ToList();
    }

    public SeatingWarnings Check(IEnumerable<PersonId> participants) =>
        new(Unseated(participants), _draft.Where(t => t.BelowMinimum).Select(t => t.TableNo).ToList());

    /// <summary>Copy the draft to the published tables. Warns, never blocks.</summary>
    public Publication Publish(IEnumerable<PersonId> participants, DateTimeOffset now)
    {
        var warnings = Check(participants);
        var first = _published is null;
        var before = _published is null ? new Dictionary<PersonId, (int, GameId)>() : Seats(_published);
        var after = Seats(_draft);
        var changed = after.Keys.Concat(before.Keys).Distinct()
            .Where(p => !before.TryGetValue(p, out var b) || !after.TryGetValue(p, out var a) || a != b)
            .ToList();

        _published = _draft.Select(t => t.Copy()).ToList();
        PublishedAt = now;
        return new Publication(first, changed, warnings);
    }

    /// <summary>
    /// A name-only member was merged into an account: their seat and hosting move to the account, in the
    /// draft and the published tables. If the account already holds a seat, the name-only seat is freed.
    /// </summary>
    public void Repoint(PersonId from, PersonId to)
    {
        Repoint(_draft, from, to);
        if (_published is not null)
        {
            Repoint(_published, from, to);
        }
    }

    private static void Repoint(List<Table> tables, PersonId from, PersonId to)
    {
        var accountSeated = tables.Any(t => t.Seats.Contains(to));
        foreach (var t in tables)
        {
            if (t.Host == from)
            {
                t.Change(to, t.MinPlayers, t.MaxPlayers);
            }

            if (t.Seats.Contains(from))
            {
                t.Replace(from, accountSeated ? null : to);
            }
        }
    }

    private static Dictionary<PersonId, (int TableNo, GameId GameId)> Seats(IEnumerable<Table> tables) =>
        tables.SelectMany(t => t.Seats.Select(p => (p, t))).ToDictionary(x => x.p, x => (x.t.TableNo, x.t.GameId));
}
