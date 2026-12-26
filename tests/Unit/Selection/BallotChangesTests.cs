using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// #113: a tap is made on the ballot as it is now. Asking for what is already so changes nothing, and nothing else on the
/// ballot changes, whatever the page was showing.
/// </summary>
public class BallotChangesTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), D = Guid.NewGuid(), E = Guid.Empty;

    private static BallotInput Ballot(Guid[] ranks, Guid[]? ok = null, Guid[]? no = null, bool any = false) => new(ranks, ok ?? [], no ?? [], null, any);

    private static void Same(BallotInput expected, BallotInput actual)
    {
        Assert.Equal(expected.Ranks, actual.Ranks);
        Assert.Equal(expected.Ok, actual.Ok);
        Assert.Equal(expected.No, actual.No);
        Assert.Equal(expected.AnyGame, actual.AnyGame);
        Assert.Equal(expected.PreferredComplexity, actual.PreferredComplexity);
    }

    /// <summary>FR-027: how heavy is said only on any game; a pick, an OK or taking any game back takes it too.</summary>
    [Fact]
    public void How_heavy_goes_with_any_game()
    {
        var any = Ballot([], any: true);
        var light = any.Prefer("Light");
        Same(any with { PreferredComplexity = "Light" }, light);
        Same(any, light.Prefer(null));
        Same(light, light.ChooseAnyGame());
        Same(Ballot([A]), Ballot([A]).Prefer("Light"));
        Same(Ballot([], any: true), Ballot([A], [B]).ChooseAnyGame());

        Same(Ballot([A]), light.Choose(A, 0));
        Same(Ballot([], [A]), light.MarkOk(A, true));
        Same(Ballot([]), light.ClearAnyGame());
        Assert.Equal("Light", BallotChanges.From(new BallotView(Guid.NewGuid(), [], [], [], null, null, AnyGame: true, PreferredComplexity: "Light"), new HashSet<Guid>()).PreferredComplexity);
    }

    [Fact]
    public void Choosing_a_place_the_game_already_holds_keeps_it() => Same(Ballot([A, B]), Ballot([A, B]).Choose(B, 1));

    [Fact]
    public void Choosing_a_place_replaces_any_game_and_the_games_own_marks() => Same(Ballot([E, A], [C]), Ballot([], [A, C]).Choose(A, 1));

    [Fact]
    public void The_next_place_is_the_last_free_one_and_a_full_ballot_or_a_picked_game_changes_nothing()
    {
        Same(Ballot([A, B]), Ballot([A]).ChooseNext(B, 3));
        Same(Ballot([A, B, C]), Ballot([A, E, C]).ChooseNext(B, 3));
        Same(Ballot([A, B, C], [D]), Ballot([A, B, C], [D]).ChooseNext(D, 3));
        Same(Ballot([A, B]), Ballot([A, B]).ChooseNext(A, 3));
        Same(Ballot([A]), Ballot([], any: true).ChooseNext(A, 3));
    }

    [Fact]
    public void Clearing_a_place_takes_out_only_the_game_seen_there()
    {
        Same(Ballot([E, B]), Ballot([A, B]).Clear(A, 0));
        Same(Ballot([C, A]), Ballot([C, A]).Clear(A, 0));
        Same(Ballot([], any: true), Ballot([], any: true).Clear(A, 0));
    }

    [Fact]
    public void Taking_a_game_out_moves_the_later_picks_up_only_when_asked_and_no_place_is_empty()
    {
        Same(Ballot([B, C]), Ballot([A, B, C]).TakeOut(A, closeUp: true));
        Same(Ballot([E, E, C]), Ballot([A, E, C]).TakeOut(A, closeUp: true));
        Same(Ballot([E, B, C]), Ballot([A, B, C]).TakeOut(A, closeUp: false));
        Same(Ballot([B]), Ballot([B]).TakeOut(A, closeUp: true));
    }

    [Fact]
    public void Two_games_change_places_once_and_only_while_both_are_there()
    {
        Same(Ballot([B, E, A]), Ballot([A, E, B]).MovePast(B, A, up: true));
        Same(Ballot([B, A]), Ballot([B, A]).MovePast(B, A, up: true));
        Same(Ballot([B, A]), Ballot([A, B]).MovePast(A, B, up: false));
        Same(Ballot([B]), Ballot([B]).MovePast(B, A, up: true));
    }

    [Fact]
    public void A_mark_is_set_or_taken_away_as_asked_however_the_ballot_stands()
    {
        Same(Ballot([A], [D]), Ballot([A], [D]).MarkOk(D, on: true));
        Same(Ballot([A]), Ballot([A]).MarkOk(D, on: false));
        Same(Ballot([B], [A]), Ballot([A, B], no: [A]).MarkOk(A, on: true, closeUp: true) with { No = [] });
        Same(Ballot([], [A]), Ballot([], any: true).MarkOk(A, on: true));
        Same(Ballot([], any: true), Ballot([], any: true).MarkOk(A, on: false));
        Same(Ballot([], no: [A], any: true), Ballot([], any: true).MarkNo(A, on: true));
        Same(Ballot([E, B], no: [C, A]), Ballot([A, B], [A], [C]).MarkNo(A, on: true));
        Same(Ballot([A], no: [C]), Ballot([A], no: [C, D]).MarkNo(D, on: false));
    }

    [Fact]
    public void An_answer_changes_that_answer_alone()
    {
        var ballot = Ballot([A, B]) with { Teach = new Dictionary<Guid, string> { [A] = "KnowsGame" } };
        Assert.Equal(new Dictionary<Guid, string> { [A] = "KnowsGame", [B] = "NeedsTeach" }, ballot.Answer(B, "NeedsTeach").Teach);
        Assert.Empty(ballot.Answer(A, null).Teach!);
        Assert.Equal([A, B], ballot.Answer(A, null).Ranks);
    }

    [Fact]
    public void A_game_no_longer_offered_leaves_its_own_place_empty()
    {
        var view = new BallotView(Guid.NewGuid(), [A, B], [C, D], [], null, null, Places: [A, E, B]);
        Same(Ballot([E, E, B], [D]), BallotChanges.From(view, new HashSet<Guid> { B, D }));
    }
}
