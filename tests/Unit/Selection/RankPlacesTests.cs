using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Votes;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>My picks on a night that is not a Democracy night (MyPicks.html): 1st, 2nd and 3rd are fixed places, and choosing a taken place takes its game off it.</summary>
[Trait("Category", "Unit")]
public class RankPlacesTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();
    private static readonly Guid E = Guid.Empty;

    [Fact]
    [Trait("Category", "Unit")]
    public void Choosing_3rd_with_no_picks_puts_the_game_3rd() =>
        Assert.Equal([E, E, A], RankPlaces.Choose([], A, 2));

    [Fact]
    [Trait("Category", "Unit")]
    public void Choosing_a_taken_place_takes_its_game_off() =>
        Assert.Equal([B], RankPlaces.Choose([A], B, 0));

    [Fact]
    [Trait("Category", "Unit")]
    public void Moving_a_ranked_game_onto_a_taken_place_takes_the_occupant_off_and_frees_its_old_place() =>
        Assert.Equal([E, B, A], RankPlaces.Choose([A, B, C], A, 2));

    [Fact]
    [Trait("Category", "Unit")]
    public void Moving_the_1st_onto_the_taken_2nd_leaves_1st_empty() =>
        Assert.Equal([E, A], RankPlaces.Choose([A, B], A, 1));

    [Fact]
    [Trait("Category", "Unit")]
    public void The_same_place_again_frees_it_and_trailing_empty_places_go() =>
        Assert.Equal([A], RankPlaces.Choose([A, E, C], C, 2));

    [Fact]
    [Trait("Category", "Unit")]
    public void Freeing_a_place_keeps_the_others_where_they_are() =>
        Assert.Equal([A, E, C], RankPlaces.Free([A, B, C], B));

    private static readonly GameId GA = GameId.New(), GB = GameId.New();
    private static readonly HashSet<GameId> Offered = [GA, GB];

    [Fact]
    [Trait("Category", "Unit")]
    public void A_ballot_keeps_a_3rd_place_pick_3rd_and_counts_it_as_the_first_preference()
    {
        var b = Ballot.Start(GameNightId.New(), PersonId.New());

        var refused = b.Cast(new RankedChoice(), new SelectionClubSettings(MaxRanks: 3), [Ballot.EmptyPlace, Ballot.EmptyPlace, GA, Ballot.EmptyPlace], [GB], [], Offered, Channel.OpenLink, false, DateTimeOffset.UnixEpoch);

        Assert.Null(refused);
        Assert.Equal([Ballot.EmptyPlace, Ballot.EmptyPlace, GA], b.Places);
        Assert.Equal([GA], b.Ranks);
        Assert.Equal([GA], b.EffectiveRanks(Offered));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void A_ballot_with_more_places_than_the_night_allows_is_refused()
    {
        var b = Ballot.Start(GameNightId.New(), PersonId.New());

        var refused = b.Cast(new RankedChoice(), new SelectionClubSettings(MaxRanks: 3), [Ballot.EmptyPlace, Ballot.EmptyPlace, Ballot.EmptyPlace, GA], [], [], Offered, Channel.OpenLink, false, DateTimeOffset.UnixEpoch);

        Assert.Equal("too-many-ranks", refused!.Code);
    }
}
