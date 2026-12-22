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
    public void Withdrawn_games_drop_out_and_later_choices_keep_their_places()
    {
        var b = New();
        Cast(b, [A, B, C]);

        Assert.Equal([Empty, B, C], b.EffectivePlaces(new HashSet<GameId> { B, C, D }));
        Assert.Equal([A], b.EffectivePlaces(new HashSet<GameId> { A }));
        Assert.Empty(b.EffectivePlaces(new HashSet<GameId> { D }));
        Assert.Equal([B, C], b.EffectiveRanks(new HashSet<GameId> { B, C, D }));
    }

    private static readonly GameId Empty = Ballot.EmptyPlace;

    private static Refusal? AnyGame(Ballot b, GameId[]? ranks = null, GameId[]? ok = null, GameId[]? no = null, bool? anyGame = true, IReadOnlyDictionary<GameId, TeachAnswer>? teach = null) =>
        b.Cast(new RankedChoice(), new SelectionClubSettings(), ranks ?? [], ok ?? [], no ?? [], Offered, Channel.OpenLink, false, Now, teach, anyGame);

    /// <summary>FR-021: any game takes the place of the ranks, OK marks and teach answers, and leaves the "Not for me" marks.</summary>
    [Fact]
    public void Any_game_clears_the_picks_and_keeps_the_no_marks()
    {
        var b = New();
        Assert.Null(b.Cast(new RankedChoice(), new SelectionClubSettings(), [A, B], [C], [D], Offered, Channel.OpenLink, false, Now,
            new Dictionary<GameId, TeachAnswer> { [A] = TeachAnswer.NeedsTeach }));

        Assert.Null(AnyGame(b, teach: new Dictionary<GameId, TeachAnswer> { [A] = TeachAnswer.KnowsGame }));

        Assert.True(b.AnyGame);
        Assert.Empty(b.Places);
        Assert.Empty(b.Ok);
        Assert.Empty(b.Teach);
        Assert.Equal([D], b.No);

        // Once on any game, the no marks sent are the ones kept, so one can be taken off again.
        Assert.Null(AnyGame(b, no: [B]));
        Assert.Equal([B], b.No);
    }

    /// <summary>The no marks kept are those of games still offered: one whose game was withdrawn never blocks the choice.</summary>
    [Fact]
    public void Any_game_keeps_no_mark_of_a_game_that_is_gone()
    {
        var b = New();
        Cast(b, [A], no: [C, D]);

        Assert.Null(b.Cast(new RankedChoice(), new SelectionClubSettings(), [], [], [], new HashSet<GameId> { A, D }, Channel.OpenLink, false, Now, anyGame: true));

        Assert.Equal([D], b.No);
    }

    [Fact]
    public void Any_game_with_a_filled_place_or_an_OK_mark_is_refused_and_changes_nothing()
    {
        var b = New();
        Cast(b, [A]);

        Assert.Equal("any-game-with-picks", AnyGame(b, ranks: [Empty, B])!.Code);
        Assert.Equal("any-game-with-picks", AnyGame(b, ok: [B])!.Code);
        Assert.Equal([A], b.Ranks);
        Assert.False(b.AnyGame);

        // An empty place is not a pick.
        Assert.Null(AnyGame(b, ranks: [Empty, Empty]));
        Assert.True(b.AnyGame);
    }

    [Fact]
    public void Ranking_a_game_or_marking_one_OK_replaces_any_game_and_nothing_else_does()
    {
        var b = New();
        Cast(b, [A], no: [D]);
        AnyGame(b);

        // Only a "Not for me", with any game left out of the request: still any game.
        Assert.Null(AnyGame(b, no: [C], anyGame: null));
        Assert.True(b.AnyGame);

        Assert.Null(AnyGame(b, ranks: [Empty, B], anyGame: null));
        Assert.False(b.AnyGame);
        Assert.Equal([Empty, B], b.Places); // the earlier A does not come back

        AnyGame(b);
        Assert.Null(AnyGame(b, ok: [C], anyGame: null));
        Assert.False(b.AnyGame);

        AnyGame(b);
        Assert.Null(AnyGame(b, anyGame: false));
        Assert.False(b.AnyGame);
    }

    [Fact]
    public void A_ballot_whose_games_were_all_withdrawn_is_not_any_game()
    {
        var b = New();
        Cast(b, [A, B]);

        Assert.Empty(b.EffectivePlaces(new HashSet<GameId> { C }));
        Assert.False(b.AnyGame);
    }

    /// <summary>Withdrawing from the night clears any game; a later choice is not touched by an older withdrawal.</summary>
    [Fact]
    public void Withdrawing_from_the_night_clears_any_game_only()
    {
        var b = New();
        Cast(b, [], no: [D]);
        AnyGame(b, no: [D]);

        Assert.False(b.WithdrawFromNight(Now.AddMinutes(-1)));
        Assert.True(b.AnyGame);
        Assert.True(b.WithdrawFromNight(Now.AddMinutes(1)));
        Assert.False(b.AnyGame);
        Assert.Equal([D], b.No);
        Assert.False(b.WithdrawFromNight(Now.AddMinutes(2)));

        var picks = New();
        Cast(picks, [A]);
        Assert.False(picks.WithdrawFromNight(Now.AddMinutes(1)));
        Assert.Equal([A], picks.Ranks);
    }

    [Fact]
    public void A_merge_record_carries_any_game_and_the_places()
    {
        var b = New();
        AnyGame(b, no: [D]);
        var back = Ballot.Restore(b.Snapshot());
        Assert.True(back.AnyGame);
        Assert.Equal([D], back.No);
    }

    /// <summary>A ballot recorded for a past night keeps its places: a game not offered leaves its own empty.</summary>
    [Fact]
    public void A_recorded_ballot_keeps_its_gaps_and_any_game()
    {
        var recorded = Ballot.Record(GameNightId.New(), PersonId.New(), [GameId.New(), Empty, A], [B], Offered, Now);
        Assert.Equal([Empty, Empty, A], recorded.Places);
        Assert.True(Ballot.Record(GameNightId.New(), PersonId.New(), [], [], Offered, Now, anyGame: true).AnyGame);
    }
}