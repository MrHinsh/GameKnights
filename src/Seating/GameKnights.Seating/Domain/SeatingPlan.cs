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

    internal void Reset(PersonId host, IEnumerable<PersonId> seats)
    {
        Host = host;
        _seats.Clear();
        _seats.AddRange(seats);
    }
}

/// <summary>
/// One game night's tables: a draft the organiser edits and, once they click Publish, a published copy
/// members see. How the draft is laid out and changed is the allocator's rule; what publishing warns
/// about and who it tells is the seating approach's. Edits after publishing stay in the draft until
/// Publish is clicked again (FR-024).
/// </summary>
/// <summary>
/// A strategy's draft kept to compare with others before one is adopted (FR-019a, T134). <see cref="Snapshot"/> holds
/// what it was built with (#55); null for a proposal built before, whose analyses read the rule data as it is now.
/// </summary>
public sealed record Proposal(
    Guid Id, string Strategy, int? GamesToRun, int Seed, DateTimeOffset At, IReadOnlyList<TableDto> Tables, IReadOnlyList<string> Warnings, bool Adopted = false,
    SeatingSnapshot? Snapshot = null);

/// <summary>What a proposal was built with, so its tables and analyses never move when the club's data changes later (#55, FR-005).</summary>
public sealed record SeatingSnapshot(ProposalRuleData RuleData);

/// <summary>
/// A proposal's placement rule data as it was when built: the Keep-apart pairs, and the newcomers as worked out then
/// (marks, the first nights with the limit then, less those marked not new). Person ids only.
/// </summary>
public sealed record ProposalRuleData(IReadOnlyList<KeepApartPairDto> KeepApart, IReadOnlyList<PersonId> Newcomers)
{
    /// <summary>A merge: the name-only person's id becomes the account's.</summary>
    public ProposalRuleData Repoint(PersonId from, PersonId to)
    {
        PersonId Moved(PersonId p) => p == from ? to : p;
        return new(KeepApart.Select(p => p with { PersonA = Moved(p.PersonA), PersonB = Moved(p.PersonB) }).ToList(),
            Newcomers.Select(Moved).Distinct().ToList());
    }

    /// <summary>True when the data names the person.</summary>
    public bool Names(PersonId person) => Newcomers.Contains(person) || KeepApart.Any(p => p.PersonA == person || p.PersonB == person);
}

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
    public Proposal Keep(string strategy, int? gamesToRun, int seed, DateTimeOffset at, TableProposal proposal, SeatingSnapshot? snapshot = null)
    {
        var kept = new Proposal(Guid.NewGuid(), strategy, gamesToRun, seed, at, proposal.Tables, proposal.Warnings ?? [], Snapshot: snapshot);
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
        _proposals = _proposals.Select(x => x with { Adopted = x.Id == proposalId }).ToList();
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

    /// <summary>
    /// A past night's tables as they ran, on a plan that never published any (a night run in the app but left
    /// unpublished, or opened by its series): the draft and the published tables become the record. A plan whose
    /// published tables are all among the record (same game and host) takes the record too, so the night ends up
    /// exactly as it ran; any other published table keeps the night as it is.
    /// </summary>
    public Refusal? RecordAsRan(IEnumerable<TableDto> tables, DateTimeOffset at)
    {
        var record = tables.ToList();
        if (_published is { Count: > 0 } && !AllAmong(PublishedView!, record))
        {
            return Refuse.Conflict("tables-exist", "That night already has tables.");
        }

        _draft = FromDtos(record);
        _published = _draft.Select(t => t.Copy()).ToList();
        PublishedAt = at;
        return null;
    }

    /// <summary>Whether every one of <paramref name="existing"/> is among <paramref name="record"/>, each matched once by game and host.</summary>
    public static bool AllAmong(IEnumerable<TableDto> existing, IEnumerable<TableDto> record)
    {
        var left = record.Select(t => (t.GameId, t.Host)).ToList();
        return existing.All(t => left.Remove((t.GameId, t.Host)));
    }

    public IReadOnlyList<TableDto> DraftView =>_draft.Select(ToDto).ToList();

    public IReadOnlyList<TableDto>? PublishedView => _published?.Select(ToDto).ToList();

    /// <summary>Lay out one table per game that runs, keeping what it can of the draft.</summary>
    public void SetGames(IReadOnlyList<TableGame> games)
    {
        _draft = FromDtos(HandSeating.LayOut(games.Select(g => new TableGameDto(g.GameId, g.Host, g.MinPlayers, g.MaxPlayers)).ToList(), DraftView));
        if (_draft.Count == 0)
        {
            // Cleared: the board is by hand again, from nothing (T254).
            _proposals = _proposals.Select(x => x with { Adopted = false }).ToList();
        }
    }

    /// <summary>The kept proposal the draft was last taken from, while the draft has tables; null when built by hand (T254).</summary>
    public Proposal? AdoptedProposal => _draft.Count == 0 ? null : _proposals.LastOrDefault(p => p.Adopted);

    /// <summary>How many people sit somewhere other than where the adopted proposal put them: the changes by hand (T254).</summary>
    public int HandChanges => AdoptedProposal is { } p ? HandSeating.ChangesFrom(p.Tables, DraftView) : 0;

    /// <summary>Take a strategy's proposal as the draft.</summary>
    public void Adopt(IReadOnlyList<TableDto> tables) => _draft = FromDtos(tables);

    /// <summary>
    /// Make an earlier build of this night the draft (History, T280). The board is then by hand: no kept draft is in
    /// use. Published tables stay as they are, so after publishing this only leaves changes to publish.
    /// </summary>
    public Refusal? RestoreBuild(TablesBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        if (build.NightId != GameNightId)
        {
            return Refuse.NotFound("build-not-found", "That build isn't one of this night's.");
        }

        _draft = FromDtos(build.Draft);
        _proposals = _proposals.Select(x => x with { Adopted = false }).ToList();
        return null;
    }

    public bool IsSameGames(IReadOnlyList<TableGame> games) =>
        games.Count == _draft.Count && games.Zip(_draft).All(x => x.First.GameId == x.Second.GameId && x.First.Host == x.Second.Host);

    public Table? TableOf(PersonId person) => _draft.FirstOrDefault(t => t.Seats.Contains(person));

    /// <summary>Seat a person at a table, moving them if they already sit elsewhere.</summary>
    public Refusal? Seat(PersonId person, int tableNo) => Apply(HandSeating.Seat(DraftView, person, tableNo));

    public Refusal? Unseat(PersonId person) => Apply(HandSeating.Unseat(DraftView, person));

    /// <summary>Organiser override: change a table's host and player limits (FR-027).</summary>
    public Refusal? OverrideTable(int tableNo, PersonId? host, int minPlayers, int maxPlayers) =>
        Apply(HandSeating.OverrideTable(DraftView, tableNo, host, minPlayers, maxPlayers));

    /// <summary>Participants with no seat, in the order given.</summary>
    public IReadOnlyList<PersonId> Unseated(IEnumerable<PersonId> participants)
    {
        var seated = _draft.SelectMany(t => t.Seats).ToHashSet();
        return participants.Where(p => !seated.Contains(p)).Distinct().ToList();
    }

    /// <summary>What publishing would warn about: anyone unseated and any table short of its minimum.</summary>
    public SeatingReview Check(IEnumerable<PersonId> participants) =>
        HandSeating.Review(DraftView, participants.ToList());

    /// <summary>Copy the draft to the published tables. Warns, never blocks.</summary>
    public SeatingPublication Publish(IEnumerable<PersonId> participants, DateTimeOffset now)
    {
        var publication = HandSeating.Publish(DraftView, PublishedView, participants.ToList());
        _published = _draft.Select(t => t.Copy()).ToList();
        PublishedAt = now;
        return publication;
    }

    /// <summary>
    /// A name-only member was merged into an account: their seat and hosting move to the account, in the
    /// draft and the published tables. If the account already holds a seat, the name-only seat is freed.
    /// </summary>
    /// <summary>The tables with either person, as a merge record keeps them (FR-006a).</summary>
    public IReadOnlyList<TableSnapshot> SnapshotOf(PersonId a, PersonId b)
    {
        static IEnumerable<TableSnapshot> Of(List<Table> tables, bool published, PersonId a, PersonId b) =>
            tables.Where(t => t.Host == a || t.Host == b || t.Seats.Contains(a) || t.Seats.Contains(b))
                .Select(t => new TableSnapshot(published, t.TableNo, t.Host.Value, [.. t.Seats.Select(s => s.Value)]));
        return [.. Of(_draft, false, a, b), .. _published is null ? [] : Of(_published, true, a, b)];
    }

    /// <summary>Undo a merge: those tables' hosts and seats go back exactly as the snapshot holds them.</summary>
    public void Restore(IEnumerable<TableSnapshot> snapshot)
    {
        foreach (var s in snapshot)
        {
            var tables = s.Published ? _published : _draft;
            tables?.FirstOrDefault(t => t.TableNo == s.TableNo)?.Reset(new PersonId(s.Host), s.Seats.Select(p => new PersonId(p)));
        }
    }

    /// <summary>
    /// A merge (#55, FR-006): the proposals whose rule data names the name-only person now name the account. Answers
    /// each changed proposal's rule data as it was, for the merge record.
    /// </summary>
    public IReadOnlyList<(Guid Proposal, ProposalRuleData RuleData)> RepointRuleData(PersonId from, PersonId to)
    {
        var was = _proposals.Where(p => p.Snapshot?.RuleData.Names(from) == true).Select(p => (p.Id, p.Snapshot!.RuleData)).ToList();
        _proposals = _proposals.Select(p => p.Snapshot?.RuleData.Names(from) == true
            ? p with { Snapshot = new SeatingSnapshot(p.Snapshot.RuleData.Repoint(from, to)) }
            : p).ToList();
        return was;
    }

    /// <summary>Undo a merge: a kept proposal's rule data goes back exactly as the merge record holds it.</summary>
    public void RestoreRuleData(Guid proposal, ProposalRuleData ruleData) =>
        _proposals = _proposals.Select(p => p.Id == proposal ? p with { Snapshot = new SeatingSnapshot(ruleData) } : p).ToList();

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

/// <summary>A table's host and seats as they stood before a merge.</summary>
public sealed record TableSnapshot(bool Published, int TableNo, Guid Host, IReadOnlyList<Guid> Seats);
