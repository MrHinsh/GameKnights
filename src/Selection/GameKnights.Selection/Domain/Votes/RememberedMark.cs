using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Votes;

/// <summary>The two marks a member gives a game they have not ranked (board 1d).</summary>
public enum Mark
{
    Ok,
    No,
}

/// <summary>
/// A member's last OK or Not for me on a game (FR-101-12, board 1d frame D): carried to later nights that offer the game,
/// shown to that member alone as "OK from last time". One per member and game; giving the game a mark again replaces it.
/// A night's ballot is never changed by it: it is only offered until the member saves.
/// </summary>
public sealed class RememberedMark
{
    private RememberedMark() { }

    public Guid Id { get; private set; }
    public PersonId PersonId { get; private set; }
    public GameId GameId { get; private set; }
    public Mark Mark { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static RememberedMark Give(PersonId person, GameId game, Mark mark, DateTimeOffset at) =>
        new() { Id = Guid.NewGuid(), PersonId = person, GameId = game, Mark = mark, At = at };

    /// <summary>The member gave the game a mark: the remembered one becomes it. Returns whether it changed.</summary>
    public bool Change(Mark mark, DateTimeOffset at)
    {
        if (Mark == mark)
        {
            return false;
        }

        Mark = mark;
        At = at;
        return true;
    }

    /// <summary>A merged name's mark becomes its account's (FR-006a).</summary>
    public void Repoint(PersonId to) => PersonId = to;

    public RememberedMarkSnapshot Snapshot() => new(Id, PersonId.Value, GameId.Value, Mark, At);

    public static RememberedMark Restore(RememberedMarkSnapshot s) =>
        new() { Id = s.Id, PersonId = new PersonId(s.Person), GameId = new GameId(s.Game), Mark = s.Mark, At = s.At };

    /// <summary>
    /// A name merged into an account: the name's marks move to the account. Where both marked the same game the later
    /// mark is kept, the account's on a tie; the other one is lost, for the merge record to keep whole.
    /// </summary>
    public static (IReadOnlyList<RememberedMark> Move, IReadOnlyList<RememberedMark> Lose) Merge(IEnumerable<RememberedMark> from, IEnumerable<RememberedMark> to)
    {
        var account = to.ToDictionary(m => m.GameId);
        var move = new List<RememberedMark>();
        var lose = new List<RememberedMark>();
        foreach (var m in from)
        {
            if (!account.TryGetValue(m.GameId, out var theirs))
            {
                move.Add(m);
            }
            else if (m.At > theirs.At)
            {
                move.Add(m);
                lose.Add(theirs);
            }
            else
            {
                lose.Add(m);
            }
        }

        return (move, lose);
    }

    /// <summary>
    /// What a ballot's marks change in the remembered ones: each game marked OK or Not for me on the ballot is remembered
    /// with that mark; a game left unmarked or ranked keeps what was remembered.
    /// </summary>
    public static IReadOnlyList<(GameId Game, Mark Mark)> From(IEnumerable<GameId> ok, IEnumerable<GameId> no) =>
        [.. ok.Select(g => (g, Mark.Ok)), .. no.Select(g => (g, Mark.No))];

    /// <summary>
    /// The remembered marks offered on a night: for games it offers that have no mark or rank on the member's ballot.
    /// </summary>
    public static (IReadOnlyList<GameId> Ok, IReadOnlyList<GameId> No) Offered(
        IEnumerable<RememberedMark> remembered, IReadOnlyCollection<GameId> offered, IEnumerable<GameId> ranked, IEnumerable<GameId> ok, IEnumerable<GameId> no)
    {
        var marked = ranked.Concat(ok).Concat(no).ToHashSet();
        var carried = remembered.Where(r => offered.Contains(r.GameId) && !marked.Contains(r.GameId)).ToList();
        return (carried.Where(r => r.Mark == Mark.Ok).Select(r => r.GameId).ToList(), carried.Where(r => r.Mark == Mark.No).Select(r => r.GameId).ToList());
    }
}

/// <summary>A remembered mark whole, kept by a merge record so an undo can put it back.</summary>
public sealed record RememberedMarkSnapshot(Guid Id, Guid Person, Guid Game, Mark Mark, DateTimeOffset At);
