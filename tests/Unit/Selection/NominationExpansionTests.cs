using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>FR-037; data-model.md Nomination.MinPlayers, Nomination.MaxPlayers, Nomination.Expansions.</summary>
public class NominationExpansionTests
{
    private static readonly PlayerRange TwoToFive = new(2, 5);
    private static readonly HostPicks Offering = new();

    private static Nomination Lords() =>
        HostCall.Nominate(Offering, new SelectionClubSettings(), [], GameNightId.New(), PersonId.New(), GameId.New(), TwoToFive, null, null, true).Value!;

    private static readonly NominationExpansion Scoundrels = new(134342, "Lords of Waterdeep: Scoundrels of Skullport", 6);

    [Fact]
    public void A_host_may_narrow_the_player_range()
    {
        var n = Lords();

        Assert.True(HostCall.SetPlayers(Offering, n, TwoToFive, 3, 4).IsSuccess);
        Assert.Equal((3, 4), (n.MinPlayers, n.MaxPlayers));
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 8)]
    public void BGGs_range_is_a_default_not_a_limit(int min, int max)
    {
        var n = Lords();

        Assert.True(HostCall.SetPlayers(Offering, n, TwoToFive, min, max).IsSuccess);
        Assert.Equal((min, max), (n.MinPlayers, n.MaxPlayers));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(4, 3)]
    public void Fewer_than_one_player_or_a_minimum_above_the_maximum_is_refused(int min, int max)
    {
        var n = Lords();

        Assert.Equal("players-out-of-range", HostCall.SetPlayers(Offering, n, TwoToFive, min, max).Refusal!.Code);
        Assert.Equal((2, 5), (n.MinPlayers, n.MaxPlayers));
    }

    [Fact]
    public void A_BGG_expansion_for_more_players_raises_the_maximum_allowed()
    {
        var n = Lords();
        HostCall.AddExpansion(Offering, n, Scoundrels);

        Assert.Equal(6, Offering.AllowedMax(n.ToOffer(), TwoToFive));
        Assert.True(HostCall.SetPlayers(Offering, n, TwoToFive, 2, 6).IsSuccess);
    }

    [Fact]
    public void A_free_text_expansion_is_kept_as_typed_and_does_not_widen_the_range()
    {
        var n = Lords();

        Assert.True(HostCall.AddExpansion(Offering, n, new NominationExpansion(null, "  Home-made quests ", null)).IsSuccess);
        Assert.Equal("Home-made quests", Assert.Single(n.Expansions).Name);
        Assert.Equal(5, Offering.AllowedMax(n.ToOffer(), TwoToFive));
    }

    [Fact]
    public void The_same_expansion_twice_or_a_blank_name_is_refused()
    {
        var n = Lords();
        HostCall.AddExpansion(Offering, n, Scoundrels);

        Assert.Equal("expansion-already-added", HostCall.AddExpansion(Offering, n, Scoundrels).Refusal!.Code);
        Assert.Equal("expansion-already-added", HostCall.AddExpansion(Offering, n, new(null, "lords of waterdeep: scoundrels of skullport", null)).Refusal!.Code);
        Assert.Equal("expansion-name", HostCall.AddExpansion(Offering, n, new(null, "  ", null)).Refusal!.Code);
    }

    [Fact]
    public void No_more_than_the_limit_of_expansions()
    {
        var n = Lords();
        for (var i = 0; i < new HostPicksSettings().MaxExpansions; i++)
        {
            HostCall.AddExpansion(Offering, n, new(null, $"Expansion {i}", null));
        }

        Assert.Equal("expansion-limit", HostCall.AddExpansion(Offering, n, new(null, "One more", null)).Refusal!.Code);
    }

    [Fact]
    public void Removing_an_expansion_keeps_the_hosts_player_range()
    {
        var n = Lords();
        HostCall.AddExpansion(Offering, n, Scoundrels);
        HostCall.SetPlayers(Offering, n, TwoToFive, 2, 6);

        Assert.True(HostCall.RemoveExpansion(Offering, n, TwoToFive, Scoundrels.Name).IsSuccess);
        Assert.Empty(n.Expansions);
        Assert.Equal((2, 6), (n.MinPlayers, n.MaxPlayers));
    }

    [Fact]
    public void Removing_an_expansion_that_is_not_there_is_refused() =>
        Assert.Equal("expansion-not-found", HostCall.RemoveExpansion(Offering, Lords(), TwoToFive, "Nope").Refusal!.Code);
}
