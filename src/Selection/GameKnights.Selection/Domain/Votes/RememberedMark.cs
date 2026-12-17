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
