using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// Remembered marks (FR-101-12, board 1d frame D): a member's last OK or Not for me on a game carries to a later night
/// that offers it, only where tonight's ballot has no mark or rank for it; a new mark replaces the remembered one.
/// </summary>
public class RememberedMarkTests
{
    private static readonly DateTimeOffset Then = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);
    private readonly PersonId _ann = PersonId.New();
    private readonly GameId _azul = new(Guid.NewGuid());
    private readonly GameId _catan = new(Guid.NewGuid());
    private readonly GameId _go = new(Guid.NewGuid());

    [Fact]
    public void A_mark_carries_to_a_later_night_that_offers_the_game_with_no_mark_on_it()
    {
        var remembered = new[] { RememberedMark.Give(_ann, _azul, Mark.Ok, Then), RememberedMark.Give(_ann, _catan, Mark.No, Then) };

        var (ok, no) = RememberedMark.Offered(remembered, [_azul, _catan, _go], [], [], []);

        Assert.Equal([_azul], ok);
        Assert.Equal([_catan], no);
    }

    [Fact]
    public void Nothing_carries_without_a_mark_for_a_game_not_offered_or_one_already_marked_or_ranked_tonight()
    {
        var remembered = new[] { RememberedMark.Give(_ann, _azul, Mark.Ok, Then), RememberedMark.Give(_ann, _catan, Mark.No, Then) };

        Assert.True(None(RememberedMark.Offered([], [_azul, _catan], [], [], [])));
        Assert.True(None(RememberedMark.Offered(remembered, [_go], [], [], [])));
        Assert.True(None(RememberedMark.Offered(remembered, [_azul, _catan], [_azul], [_catan], [])));
    }

    [Fact]
    public void A_new_mark_changes_the_remembered_one_and_the_same_mark_changes_nothing()
    {
        var mark = RememberedMark.Give(_ann, _azul, Mark.Ok, Then);

        Assert.False(mark.Change(Mark.Ok, Then.AddDays(7)));
        Assert.Equal(Then, mark.At);
        Assert.True(mark.Change(Mark.No, Then.AddDays(7)));
        Assert.Equal(Mark.No, mark.Mark);
        Assert.Equal(Then.AddDays(7), mark.At);
    }

    [Fact]
    public void A_ballots_ok_and_not_for_me_are_what_is_remembered_and_ranked_games_are_not()
    {
        Assert.Equal([(_azul, Mark.Ok), (_catan, Mark.No)], RememberedMark.From([_azul], [_catan]));
    }

    private static bool None((IReadOnlyList<GameId> Ok, IReadOnlyList<GameId> No) x) => x.Ok.Count == 0 && x.No.Count == 0;
}
