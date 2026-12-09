using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Seating.Domain;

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

/// <summary>
/// One game night's tables: a draft the organiser edits and, once they click Publish, a published copy
/// members see. How the draft is laid out and changed is the allocator's rule; what publishing warns
/// about and who it tells is the seating approach's. Edits after publishing stay in the draft until
/// Publish is clicked again (FR-024).
/// </summary>
/// <summary>A strategy's draft kept to compare with others before one is adopted (FR-019a, T134).</summary>
public sealed record Proposal(
    Guid Id, string Strategy, int? GamesToRun, int Seed, DateTimeOffset At, IReadOnlyList<TableDto> Tables, IReadOnlyList<string> Warnings);

public sealed class SeatingPlan
{
    /// <summary>The most proposals kept; the oldest goes first.</summary>
    public const int ProposalsKept = 6;

    private List<Table> _draft = [];
    private List<Table>? _published;
    private List<Proposal> _proposals = [];

    /// <summary>The organiser's number of games to run, or null for a strategy to propose one (FR-021, T145).</summary>
    public int? GamesToRun { get; private set; }

    /// <summary>This night's points per rank, or null for the club's (FR-021a, T146).</summary>
    public PointsPerRank? Points { get; private set; }

    /// <summary>Drafts from strategies, newest last, to compare; none is the draft until adopted.</summary>
    public IReadOnlyList<Proposal> Proposals => _proposals;

    public void SetGamesToRun(int? count) => GamesToRun = count is > 0 ? count : null;

    public void SetPoints(PointsPerRank? points) => Points = points;

    /// <summary>Keep a strategy's draft to compare; the oldest is dropped past <see cref="ProposalsKept"/>.</summary>
    public Proposal Keep(string strategy, int? gamesToRun, int seed, DateTimeOffset at, TableProposal proposal)
    {
        var kept = new Proposal(Guid.NewGuid(), strategy, gamesToRun, seed, at, proposal.Tables, proposal.Warnings ?? []);
        _proposals.Add(kept);
        if (_proposals.Count > ProposalsKept)
        {
            _proposals.RemoveAt(0);
        }

        return kept;
    }

    /// <summary>Make a kept proposal the draft; the proposals stay to compare.</summary>
    public Refusal? AdoptProposal(Guid proposalId)
    {
        if (_proposals.FirstOrDefault(p => p.Id == proposalId) is not { } p)
        {
            return Refuse.NotFound("proposal-not-found", "That draft isn't kept any more. Build tables again.");
        }

        Adopt(p.Tables);
        return null;
    }

    /// <summary>Add a table for a game and its host, seated at it, at the end (By hand, T138).</summary>
    public Refusal? AddTable(TableGame game, int? tableLimit)
    {
        if (_draft.Any(t => t.Host == game.Host))
        {
            return Refuse.Conflict("one-game-per-host", "That host already runs a table. Drop or change it first.");
        }

        if (tableLimit is > 0 && _draft.Count >= tableLimit)
        {
            return Refuse.Conflict("table-limit", $"The venue has {tableLimit} tables, so at most {tableLimit} games can run.");
        }

        RemoveSeat(game.Host);
        var no = _draft.Count == 0 ? 1 : _draft.Max(t => t.TableNo) + 1;
        _draft.Add(new Table(no, game.GameId, game.Host, game.MinPlayers, game.MaxPlayers));
        return null;
    }

    /// <summary>Drop a table; its people go back to not seated.</summary>
    public Refusal? RemoveTable(int tableNo)
    {
        if (_draft.RemoveAll(t => t.TableNo == tableNo) == 0)
        {
            return Refuse.NotFound("table-not-found", "There's no such table in the draft.");
        }

        return null;
    }

    /// <summary>
    /// Change a table's game (and so its host): the players stay; the new host takes the first seat, moving
    /// from another table if seated there; the old host stays on as a player if there is room.
    /// </summary>
    public Refusal? SwapGame(int tableNo, TableGame game)
    {
        if (_draft.FirstOrDefault(t => t.TableNo == tableNo) is not { } table)
        {
            return Refuse.NotFound("table-not-found", "There's no such table in the draft.");
        }

        if (_draft.Any(t => t.TableNo != tableNo && t.Host == game.Host))
        {
            return Refuse.Conflict("one-game-per-host", "That host already runs another table.");
        }

        RemoveSeatElsewhere(game.Host, tableNo);
        var players = table.Seats.Where(p => p != game.Host).Take(Math.Max(0, game.MaxPlayers - 1));
        var i = _draft.IndexOf(table);
        _draft[i] = new Table(tableNo, game.GameId, game.Host, game.MinPlayers, game.MaxPlayers, players.Prepend(game.Host));
        return null;
    }

    private void RemoveSeat(PersonId person) => RemoveSeatElsewhere(person, null);

    private void RemoveSeatElsewhere(PersonId person, int? except)
    {
        foreach (var t in _draft.Where(t => t.TableNo != except && t.Seats.Contains(person)))
        {
            t.Replace(person, null);
        }
    }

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

    /// <summary>A past night's tables as they ran: the draft and the published tables are the same.</summary>
    public static SeatingPlan Record(GameNightId night, IEnumerable<TableDto> tables, DateTimeOffset at)
    {
        var list = FromDtos(tables);
        return new() { Id = Guid.NewGuid(), GameNightId = night, _draft = list, _published = list.Select(t => t.Copy()).ToList(), PublishedAt = at };
    }

    public IReadOnlyList<TableDto> DraftView => _draft.Select(ToDto).ToList();

    public IReadOnlyList<TableDto>? PublishedView => _published?.Select(ToDto).ToList();

    /// <summary>Lay out one table per game that runs, as the allocator does it.</summary>
    public void SetGames(IAllocator allocator, IReadOnlyList<TableGame> games) =>
        _draft = FromDtos(allocator.LayOut(games.Select(g => new TableGameDto(g.GameId, g.Host, g.MinPlayers, g.MaxPlayers)).ToList(), DraftView));

    /// <summary>Take a strategy's proposal as the draft.</summary>
    public void Adopt(IReadOnlyList<TableDto> tables) => _draft = FromDtos(tables);

    public bool IsSameGames(IReadOnlyList<TableGame> games) =>
        games.Count == _draft.Count && games.Zip(_draft).All(x => x.First.GameId == x.Second.GameId && x.First.Host == x.Second.Host);

    public Table? TableOf(PersonId person) => _draft.FirstOrDefault(t => t.Seats.Contains(person));

    /// <summary>Seat a person at a table, moving them if they already sit elsewhere.</summary>
    public Refusal? Seat(IAllocator allocator, PersonId person, int tableNo) => Apply(allocator.Seat(DraftView, person, tableNo));

    public Refusal? Unseat(IAllocator allocator, PersonId person) => Apply(allocator.Unseat(DraftView, person));

    /// <summary>Organiser override: change a table's host and player limits (FR-027).</summary>
    public Refusal? OverrideTable(IAllocator allocator, int tableNo, PersonId host, int minPlayers, int maxPlayers) =>
        Apply(allocator.OverrideTable(DraftView, tableNo, host, minPlayers, maxPlayers));

    /// <summary>Participants with no seat, in the order given.</summary>
    public IReadOnlyList<PersonId> Unseated(IEnumerable<PersonId> participants)
    {
        var seated = _draft.SelectMany(t => t.Seats).ToHashSet();
        return participants.Where(p => !seated.Contains(p)).Distinct().ToList();
    }

    /// <summary>What publishing would warn about, as the seating approach reviews it.</summary>
    public SeatingReview Check(ISeatingApproach approach, IEnumerable<PersonId> participants) =>
        approach.Review(DraftView, participants.ToList());

    /// <summary>Copy the draft to the published tables. Warns, never blocks.</summary>
    public SeatingPublication Publish(ISeatingApproach approach, IEnumerable<PersonId> participants, DateTimeOffset now)
    {
        var publication = approach.Publish(DraftView, PublishedView, participants.ToList());
        _published = _draft.Select(t => t.Copy()).ToList();
        PublishedAt = now;
        return publication;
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

    private Refusal? Apply(Result<IReadOnlyList<TableDto>> changed)
    {
        if (!changed.IsSuccess)
        {
            return changed.Refusal;
        }

        _draft = FromDtos(changed.Value!);
        return null;
    }

    private static TableDto ToDto(Table t) => new(t.TableNo, t.GameId, t.Host, t.MinPlayers, t.MaxPlayers, t.Seats.ToList());

    private static List<Table> FromDtos(IEnumerable<TableDto> tables) =>
        tables.Select(t => new Table(t.TableNo, t.GameId, t.Host, t.MinPlayers, t.MaxPlayers, t.Seats)).ToList();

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
}