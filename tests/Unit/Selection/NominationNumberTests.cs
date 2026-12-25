using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// FR-019, Nomination.Number: a host's games are numbered 1 to the most a host may bring; a game keeps its
/// number, and a game offered for a number in use takes the place of the one there.
/// </summary>
public class NominationNumberTests
{
    private static readonly GameNightId Night = GameNightId.New();
    private static readonly PersonId Host = PersonId.New();

    private static Result<Nomination> Nominate(List<Nomination> all, int? number = null, GameId? game = null, bool preferred = false, int limit = 3, int? min = null, int? max = null)
    {
        var r = HostCall.Nominate(new HostPicks(), new SelectionClubSettings(MaxNominationsPerHost: limit), all.Where(n => !n.Withdrawn).ToList(),
            Night, Host, game ?? GameId.New(), new PlayerRange(2, 5), min, max, preferred, number);
        if (r.IsSuccess)
        {
            all.Add(r.Value!);
        }

        return r;
    }

    private static int[] Numbers(List<Nomination> all) => all.Where(n => !n.Withdrawn).Select(n => n.Number).ToArray();

    [Fact]
    public void With_no_number_a_game_takes_the_lowest_free_one_and_never_replaces()
    {
        var all = new List<Nomination>();
        Nominate(all);
        Nominate(all);
        Nominate(all);
        Assert.Equal([1, 2, 3], Numbers(all));

        HostCall.Withdraw(all[1]);
        Assert.Equal([1, 3], Numbers(all));
        Nominate(all);
        Assert.Equal([1, 3, 2], Numbers(all));

        Assert.Equal("nomination-limit", Nominate(all).Refusal!.Code);
        Assert.Equal(3, Numbers(all).Length);
    }

    [Fact]
    public void Marking_a_game_preferred_or_withdrawing_one_moves_no_other()
    {
        var all = new List<Nomination>();
        Nominate(all);
        Nominate(all);
        Nominate(all);

        HostCall.MarkPreferred(all[2], all);
        Assert.Equal([1, 2, 3], Numbers(all));
        HostCall.Withdraw(all[0]);
        Assert.Equal([2, 3], Numbers(all));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(4)]
    public void A_number_outside_the_clubs_is_refused(int number)
    {
        var all = new List<Nomination>();
        Assert.Equal("nomination-number-invalid", Nominate(all, number).Refusal!.Code);
        Assert.Empty(all);
        // The most is the club's setting.
        Assert.Equal("nomination-number-invalid", Nominate(all, 2, limit: 1).Refusal!.Code);
        Assert.True(Nominate(all, 4, limit: 4).IsSuccess);
    }

    [Fact]
    public void A_number_in_use_replaces_the_game_there_and_does_not_count_towards_the_limit()
    {
        var all = new List<Nomination>();
        Nominate(all);
        var second = Nominate(all, preferred: true).Value!;
        Nominate(all);

        var chosen = Nominate(all, 2).Value!;

        Assert.True(second.Withdrawn);
        Assert.Equal(2, chosen.Number);
        Assert.Equal([1, 3, 2], Numbers(all));
        // A replaced preferred game does not pass that mark on, as with any withdrawal.
        Assert.DoesNotContain(all, n => n.Preferred);
    }

    /// <summary>A merge can leave a host with more games than the limit: replacing one adds no game, a new one still does.</summary>
    [Fact]
    public void A_host_over_the_limit_can_replace_a_game_but_not_add_one()
    {
        var all = new List<Nomination>();
        for (var i = 0; i < 5; i++)
        {
            Nominate(all, limit: 5);
        }

        Assert.True(Nominate(all, 2).IsSuccess);

        Assert.Equal([1, 3, 4, 5, 2], Numbers(all));
        Assert.Equal("nomination-limit", Nominate(all).Refusal!.Code);
        Assert.Equal("already-nominated", Nominate(all, 1, all.Last().GameId).Refusal!.Code);
    }

    [Fact]
    public void A_refused_choice_leaves_the_game_that_was_there()
    {
        var all = new List<Nomination>();
        var first = Nominate(all, preferred: true).Value!;
        var second = Nominate(all).Value!;

        // Offered already, at another number and at its own.
        Assert.Equal("already-nominated", Nominate(all, 1, second.GameId).Refusal!.Code);
        Assert.Equal("already-nominated", Nominate(all, 1, first.GameId).Refusal!.Code);
        Assert.Equal("players-out-of-range", Nominate(all, 1, min: 4, max: 3).Refusal!.Code);

        Assert.False(first.Withdrawn);
        Assert.True(first.Preferred);
        Assert.Equal([1, 2], Numbers(all));
    }

    [Fact]
    public void A_merge_keeps_the_accounts_numbers_and_undoing_it_gives_the_moved_ones_back()
    {
        var account = PersonId.New();
        var theirs = new List<Nomination>();
        Nominate(theirs, 2);
        Nominate(theirs, 3);
        var own = HostCall.Nominate(new HostPicks(), new SelectionClubSettings(), [], Night, account, GameId.New(), new PlayerRange(2, 5), null, null, false, 2).Value!;
        var all = new List<Nomination> { own, theirs[0], theirs[1] };

        HostCall.Repoint(theirs[0], Host, account, all);
        HostCall.Repoint(theirs[1], Host, account, all);

        // The account's 2 stays; the game that moves onto it takes the lowest free one, and a free number is kept.
        Assert.Equal((2, 1, 3), (own.Number, theirs[0].Number, theirs[1].Number));
        HostCall.GiveBack(theirs[0], Host, Host, 2, all);
        Assert.Equal((Host, 2), (theirs[0].HostPersonId, theirs[0].Number));
    }

    /// <summary>A record kept while two of a host's games shared a number (requests that arrived together): given back, each has its own.</summary>
    [Fact]
    public void Games_given_back_with_one_number_between_them_each_get_their_own()
    {
        var account = PersonId.New();
        var all = new List<Nomination>();
        Nominate(all, 1);
        Nominate(all, 2);
        foreach (var n in all)
        {
            HostCall.Repoint(n, Host, account, all);
        }

        foreach (var n in all)
        {
            HostCall.GiveBack(n, Host, Host, 1, all);
        }

        Assert.All(all, n => Assert.Equal(Host, n.HostPersonId));
        Assert.Equal([1, 2], Numbers(all));
    }
}
