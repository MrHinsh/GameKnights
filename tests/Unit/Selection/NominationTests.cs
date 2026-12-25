using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>data-model.md Nomination.Preferred, Nomination.MinPlayers, Nomination.MaxPlayers; FR-011 to FR-013.</summary>
public class NominationTests
{
    private static readonly GameNightId Night = GameNightId.New();
    private static readonly PersonId Host = PersonId.New();
    private static readonly PlayerRange TwoToFive = new(2, 5);

    private static Result<Nomination> Nominate(List<Nomination> active, GameId? game = null, int? min = null, int? max = null, bool preferred = false, int limit = 3)
    {
        var r = HostCall.Nominate(new HostPicks(), new SelectionClubSettings(MaxNominationsPerHost: limit), active, Night, Host, game ?? GameId.New(), TwoToFive, min, max, preferred);
        if (r.IsSuccess)
        {
            active.Add(r.Value!);
        }

        return r;
    }

    [Fact]
    public void A_host_may_nominate_up_to_the_limit_and_no_more()
    {
        var active = new List<Nomination>();
        Nominate(active);
        Nominate(active);
        Nominate(active);

        Assert.Equal("nomination-limit", Nominate(active).Refusal!.Code);
        Assert.Equal(3, active.Count);
    }

    [Fact]
    public void The_limit_is_the_clubs_setting() =>
        Assert.Equal("nomination-limit", Nominate([Nominate([], limit: 1).Value!], limit: 1).Refusal!.Code);

    [Fact]
    public void The_same_game_twice_is_refused()
    {
        var game = GameId.New();
        var active = new List<Nomination>();
        Nominate(active, game);

        Assert.Equal("already-nominated", Nominate(active, game).Refusal!.Code);
    }

    [Fact]
    public void No_game_is_preferred_until_the_host_says_so_and_at_most_one_is()
    {
        var active = new List<Nomination>();
        var first = Nominate(active).Value!;
        var second = Nominate(active).Value!;
        Assert.False(first.Preferred);
        Assert.False(second.Preferred);
        HostCall.MarkPreferred(first, active);

        var third = Nominate(active, preferred: true).Value!;

        Assert.True(third.Preferred);
        Assert.Single(active, n => n.Preferred);
    }

    [Fact]
    public void Marking_another_game_preferred_unmarks_the_rest()
    {
        var active = new List<Nomination>();
        Nominate(active);
        var second = Nominate(active).Value!;

        HostCall.MarkPreferred(second, active);

        Assert.Equal([second], active.Where(n => n.Preferred));
    }

    [Fact]
    public void Players_default_to_the_BGG_range()
    {
        var n = Nominate([]).Value!;

        Assert.Equal((2, 5), (n.MinPlayers, n.MaxPlayers));
    }

    [Fact]
    public void A_host_may_narrow_the_player_range()
    {
        var n = Nominate([], min: 3, max: 4).Value!;

        Assert.Equal((3, 4), (n.MinPlayers, n.MaxPlayers));
    }

    [Fact]
    public void A_host_may_offer_more_or_fewer_players_than_BGG_says() =>
        Assert.Equal((1, 7), (Nominate([], min: 1, max: 7).Value!.MinPlayers, Nominate([], min: 1, max: 7).Value!.MaxPlayers));

    [Theory]
    [InlineData(0, 5)]
    [InlineData(4, 3)]
    public void No_players_or_a_minimum_above_the_maximum_is_refused(int min, int max) =>
        Assert.Equal("players-out-of-range", Nominate([], min: min, max: max).Refusal!.Code);

    [Fact]
    public void Withdrawing_the_preferred_game_leaves_no_game_preferred_until_the_host_chooses()
    {
        var active = new List<Nomination>();
        var first = Nominate(active, preferred: true).Value!;
        var second = Nominate(active).Value!;

        HostCall.Withdraw(first);

        Assert.True(first.Withdrawn);
        Assert.False(first.Preferred);
        Assert.False(second.Preferred);
    }

    [Fact]
    public void Withdrawing_a_game_empties_its_own_place_and_leaves_the_later_choices_in_theirs()
    {
        GameId a = GameId.New(), b = GameId.New(), c = GameId.New();
        var ballot = Ballot.Start(Night, PersonId.New());
        ballot.Cast(new RankedChoice(), new SelectionClubSettings(), [a, b, c], [], [], new HashSet<GameId> { a, b, c }, Channel.OpenLink, false, DateTimeOffset.UnixEpoch);

        // a is withdrawn: b stays the 2nd choice and c the 3rd (FR-017, FR-018); in order they are b, then c.
        Assert.Equal([Ballot.EmptyPlace, b, c], ballot.EffectivePlaces(new HashSet<GameId> { b, c }));
        Assert.Equal([b, c], ballot.EffectiveRanks(new HashSet<GameId> { b, c }));
    }
}
