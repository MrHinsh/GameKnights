using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Votes;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Unit.Selection;

public class BallotTests
{
    private static readonly GameId A = GameId.New(), B = GameId.New(), C = GameId.New(), D = GameId.New();
    private static readonly HashSet<GameId> Offered = [A, B, C, D];
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 19, 0, 0, TimeSpan.Zero);

    private static Refusal? Cast(Ballot b, GameId[] ranks, GameId[]? ok = null, GameId[]? no = null, int max = 3) =>
        b.Cast(new RankedChoice(), new SelectionClubSettings(MaxRanks: max), ranks, ok ?? [], no ?? [], Offered, Channel.OpenLink, false, Now);

    private static Ballot New() => Ballot.Start(GameNightId.New(), PersonId.New());

    [Fact]
    public void A_valid_ballot_is_stored()
    {
        var b = New();

        Assert.Null(Cast(b, [A, B], ok: [C], no: [D]));
        Assert.Equal([A, B], b.Ranks);
        Assert.Equal([C], b.Ok);
        Assert.Equal([D], b.No);
        Assert.Equal(Now, b.UpdatedAt);
    }

    [Fact]
    public void A_ballot_with_no_ranked_game_is_allowed_for_someone_who_signs_up_without_picking() =>
        Assert.Null(Cast(New(), []));

    [Fact]
    public void No_more_than_the_rank_limit() =>
        Assert.Equal("too-many-ranks", Cast(New(), [A, B, C, D], max: 3)!.Code);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_game_has_only_one_state(bool clashWithOk)
    {
        var refused = clashWithOk ? Cast(New(), [A], ok: [A]) : Cast(New(), [A], no: [A]);

        Assert.Equal("game-marked-twice", refused!.Code);
    }

    [Fact]
    public void Only_offered_games_can_be_marked() =>
        Assert.Equal("game-not-offered", Cast(New(), [GameId.New()])!.Code);

    [Fact]
    public void A_refused_change_leaves_the_ballot_as_it_was()
    {
        var b = New();
        Cast(b, [A]);

        Cast(b, [A, B, C, D]);

        Assert.Equal([A], b.Ranks);
    }

    [Fact]
    public void A_ballot_can_be_changed_again()
    {
        var b = New();
        Cast(b, [A, B]);

        Assert.Null(Cast(b, [C]));
        Assert.Equal([C], b.Ranks);
    }

    [Fact]
    public void Withdrawn_games_drop_out_so_later_choices_move_up()
    {
        var b = New();
        Cast(b, [A, B, C]);

        Assert.Equal([B, C], b.EffectiveRanks(new HashSet<GameId> { B, C, D }));
    }
}
