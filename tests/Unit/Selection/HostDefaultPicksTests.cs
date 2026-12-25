using GameKnights.Selection.Domain.Phases;
using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>FR-016a: a host's picks default to their own nominations, preferred first, until they change them.</summary>
public class HostDefaultPicksTests
{
    private static readonly GameNightId Night = GameNightId.New();
    private static readonly PersonId Host = PersonId.New(), Voter = PersonId.New();
    private static readonly GameId A = GameId.New(), B = GameId.New(), C = GameId.New();
    private static readonly HashSet<PersonId> Coming = [Host, Voter];
    private static readonly Phase[] Opened = [Phase.Create(Night, "HostCall", null, null), Phase.Create(Night, "Voting", null, null)];

    [Fact]
    public void A_host_who_has_not_voted_counts_with_their_nominations_preferred_first()
    {
        var ballots = Ballot.WithHostDefaults(Night, [], [(Host, A, false, 1), (Host, B, true, 2)], Coming, Opened, "Voting");

        var host = Assert.Single(ballots);
        Assert.Equal(Host, host.PersonId);
        Assert.Equal([B, A], host.Ranks);
        Assert.True(host.IsDefault);
    }

    /// <summary>FR-020: the preferred game first, then the rest by their numbers, whatever order they were offered in.</summary>
    [Fact]
    public void A_hosts_own_games_stand_in_preferred_first_then_by_number_from_the_1st_down()
    {
        var ballots = Ballot.WithHostDefaults(Night, [], [(Host, A, false, 3), (Host, B, false, 1), (Host, C, true, 2)], Coming, Opened, "Voting");

        Assert.Equal([C, B, A], Assert.Single(ballots).Places);
    }

    [Fact]
    public void A_host_on_any_game_has_chosen_so_their_games_do_not_stand_in()
    {
        var own = Ballot.Start(Night, Host);
        Assert.Null(own.Cast(new GameKnights.Selection.ParticipantChoice.RankedChoice.RankedChoice(), new(), [], [], [], new HashSet<GameId> { A }, GameKnights.SharedKernel.Events.Channel.OpenLink, false, DateTimeOffset.UnixEpoch, anyGame: true));

        var counted = Assert.Single(Ballot.WithHostDefaults(Night, [own], [(Host, A, true, 1)], Coming, Opened, "Voting"));

        Assert.True(counted.AnyGame);
        Assert.Empty(counted.Ranks);
    }

    [Fact]
    public void A_host_who_has_voted_keeps_their_own_ballot()
    {
        var own = Ballot.Start(Night, Host);

        var ballots = Ballot.WithHostDefaults(Night, [own], [(Host, A, true, 1)], Coming, Opened, "Voting");

        Assert.Same(own, Assert.Single(ballots));
        Assert.False(own.IsDefault);
    }

    [Fact]
    public void Voters_who_host_nothing_get_no_default()
    {
        var voter = Ballot.Start(Night, Voter);

        var ballots = Ballot.WithHostDefaults(Night, [voter], [(Host, C, true, 1)], Coming, Opened, "Voting");

        Assert.Equal(2, ballots.Count);
        Assert.DoesNotContain(ballots, b => b.PersonId == Voter && b.IsDefault);
        Assert.Contains(ballots, b => b.PersonId == Host && b.IsDefault && b.Ranks.SequenceEqual([C]));
    }

    [Fact]
    public void A_night_never_opened_for_voting_counts_only_the_ballots_cast()
    {
        var voter = Ballot.Start(Night, Voter);

        var ballots = Ballot.WithHostDefaults(Night, [voter], [(Host, A, true, 1)], Coming, [], "Voting");

        Assert.Same(voter, Assert.Single(ballots));
    }

    /// <summary>FR-022: nobody who has withdrawn has a choice: not one they cast, nor their own games standing in.</summary>
    [Fact]
    public void Someone_not_coming_counts_for_nothing_and_a_host_who_comes_back_has_their_games_stand_in_again()
    {
        var voter = Ballot.Start(Night, Voter);

        Assert.Empty(Ballot.WithHostDefaults(Night, [voter], [(Host, A, true, 1)], new HashSet<PersonId>(), Opened, "Voting"));
        Assert.Equal([A], Assert.Single(Ballot.WithHostDefaults(Night, [voter], [(Host, A, true, 1)], new HashSet<PersonId> { Host }, Opened, "Voting")).Ranks);
    }

    /// <summary>A past night the import brought in keeps every ballot in its file: nobody withdrew from it here.</summary>
    [Fact]
    public void A_night_never_opened_for_voting_counts_a_ballot_whose_voter_has_no_registration()
    {
        var voter = Ballot.Start(Night, Voter);

        Assert.Same(voter, Assert.Single(Ballot.WithHostDefaults(Night, [voter], [], new HashSet<PersonId>(), [], "Voting")));
    }
}
