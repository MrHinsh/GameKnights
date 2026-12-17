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
    private static readonly Phase[] Opened = [Phase.Create(Night, "HostCall", null, null), Phase.Create(Night, "Voting", null, null)];

    [Fact]
    public void A_host_who_has_not_voted_counts_with_their_nominations_preferred_first()
    {
        var ballots = Ballot.WithHostDefaults(Night, [], [(Host, A, false), (Host, B, true)], Opened, "Voting");

        var host = Assert.Single(ballots);
        Assert.Equal(Host, host.PersonId);
        Assert.Equal([B, A], host.Ranks);
        Assert.True(host.IsDefault);
    }

    [Fact]
    public void A_host_who_has_voted_keeps_their_own_ballot()
    {
        var own = Ballot.Start(Night, Host);

        var ballots = Ballot.WithHostDefaults(Night, [own], [(Host, A, true)], Opened, "Voting");

        Assert.Same(own, Assert.Single(ballots));
        Assert.False(own.IsDefault);
    }

    [Fact]
    public void Voters_who_host_nothing_get_no_default()
    {
        var voter = Ballot.Start(Night, Voter);

        var ballots = Ballot.WithHostDefaults(Night, [voter], [(Host, C, true)], Opened, "Voting");

        Assert.Equal(2, ballots.Count);
        Assert.DoesNotContain(ballots, b => b.PersonId == Voter && b.IsDefault);
        Assert.Contains(ballots, b => b.PersonId == Host && b.IsDefault && b.Ranks.SequenceEqual([C]));
    }

    [Fact]
    public void A_night_never_opened_for_voting_counts_only_the_ballots_cast()
    {
        var voter = Ballot.Start(Night, Voter);

        var ballots = Ballot.WithHostDefaults(Night, [voter], [(Host, A, true)], [], "Voting");

        Assert.Same(voter, Assert.Single(ballots));
    }
}
