using GameKnights.SharedKernel;
using GameKnights.Stats.Contracts;
using GameKnights.Stats.Domain;

namespace GameKnights.Tests.Unit.Stats;

/// <summary>
/// "Your weight" (board 34, Me tab; T249) and the My collection tab (board 34; T253) against a small history with known
/// seats, game weights, votes and BGG collections.
/// </summary>
[Trait("Category", "Unit")]
public class StatsWeightAndCollectionTests
{
    private static readonly GameId A = new(Guid.Parse("00000000-0000-0000-0000-00000000000a"));
    private static readonly GameId B = new(Guid.Parse("00000000-0000-0000-0000-00000000000b"));
    private static readonly GameId C = new(Guid.Parse("00000000-0000-0000-0000-00000000000c"));
    private static readonly PersonId[] P = [.. Enumerable.Range(0, 6).Select(i => new PersonId(new Guid(i, 0, 0, new byte[8])))];

    /// <summary>
    /// 1 Dec 2025: A hosted by P1 with P3.
    /// 5 Jan 2026: A hosted by P1 with P2; B hosted by P3 with P4. P2 votes A, B; P4 votes B. P1 offers A, P3 offers B.
    /// 2 Feb 2026: C (no weight) hosted by P1 with P2; B hosted by P2 with P1.
    /// Weights: A 2.0, B 4.0, C none.
    /// </summary>
    private static ClubHistory History() => new(
        [
            new HeldNight(GameNightId.New(), new DateOnly(2025, 12, 1), [new PlayedTable(A, P[1], [P[3]])], [P[1], P[3]], [new Offer(A, P[1], false)], []),
            new HeldNight(GameNightId.New(), new DateOnly(2026, 1, 5),
                [new PlayedTable(A, P[1], [P[2]]), new PlayedTable(B, P[3], [P[4]])],
                [P[1], P[2], P[3], P[4]],
                [new Offer(A, P[1], false), new Offer(B, P[3], false)],
                [new Vote(P[2], [A, B]), new Vote(P[4], [B])]),
            new HeldNight(GameNightId.New(), new DateOnly(2026, 2, 2),
                [new PlayedTable(C, P[1], [P[2]]), new PlayedTable(B, P[2], [P[1]])],
                [P[1], P[2]], [], []),
        ],
        new Dictionary<GameId, GameFacts> { [A] = new("Azul", 2.0m, 1), [B] = new("Brass", 4.0m, 2), [C] = new("Codenames", 0m, 3) },
        P.Skip(1).Select((p, i) => (p, $"Person {i + 1}")).ToDictionary(x => x.p, x => x.Item2));

    /// <summary>P1 owns Azul, Brass and Everdell (never run); P2 and P4 want Azul, P3 wants Everdell, P1 wants Brass. P5 has no BGG username.</summary>
    private static ClubCollections Collections() => new(
        new Dictionary<PersonId, IReadOnlyList<OwnedGame>>
        {
            [P[1]] = [new(1, "Azul"), new(2, "Brass"), new(5, "Everdell")],
            [P[2]] = [],
        },
        new Dictionary<int, IReadOnlyList<PersonId>> { [1] = [P[2], P[4]], [5] = [P[3]], [2] = [P[1]] },
        P.Skip(1).Select((p, i) => (p, $"Person {i + 1}")).ToDictionary(x => x.p, x => x.Item2),
        "v1");

    private static Dictionary<PersonId, MyStatsView> Members(int? year)
    {
        var h = History();
        return StatsCalculator.WithWeightPercentiles(StatsCalculator.PeopleIn(h, year).ToDictionary(p => p, p => StatsCalculator.Member(h, p, year, 0)));
    }

    [Fact]
    public void Your_weight_averages_the_tables_you_played_against_the_clubs_leaving_out_games_with_no_weight()
    {
        var w = Members(2026)[P[1]].Weight!;
        Assert.Equal((2, 3.0m, 3.33m), (w.Tables, w.You, w.Club));
        Assert.Equal([new MonthlyWeight(2026, 1, 2.0m), new MonthlyWeight(2026, 2, 4.0m)], w.Months);
        Assert.Equal(("Brass", "Azul"), (w.Heaviest!.Name, w.Lightest!.Name));
    }

    [Fact]
    public void You_play_heavier_than_the_share_of_other_members_with_a_lower_average()
    {
        var m = Members(2026);
        // Averages: P1 3.0, P2 3.0, P3 4.0, P4 4.0.
        Assert.Equal(67, m[P[3]].Weight!.HeavierThanPct);
        Assert.Equal(0, m[P[1]].Weight!.HeavierThanPct);
    }

    [Fact]
    public void Your_weight_follows_the_year()
    {
        var w = Members(2025)[P[1]].Weight!;
        Assert.Equal((1, 2.0m, 2.0m), (w.Tables, w.You, w.Club));
        Assert.Equal([new MonthlyWeight(2025, 12, 2.0m)], w.Months);
    }

    [Fact]
    public void A_member_whose_tables_have_no_weight_has_no_average()
    {
        var h = new ClubHistory(
            [new HeldNight(GameNightId.New(), new DateOnly(2026, 3, 2), [new PlayedTable(C, P[5], [])], [P[5]], [], [])],
            new Dictionary<GameId, GameFacts> { [C] = new("Codenames", 0m, 3) },
            new Dictionary<PersonId, string>());
        var w = StatsCalculator.Member(h, P[5], 2026, 0).Weight!;
        Assert.Null(w.You);
        Assert.Empty(w.Months);
    }

    [Fact]
    public void Played_from_your_collection_counts_tables_run_with_the_last_night_and_whether_you_hosted()
    {
        var k = StatsCalculator.Collection(History(), Collections(), P[1], 2026);
        Assert.Equal(
            [new OwnedGamePlayed("Brass", 2, new DateOnly(2026, 2, 2), false), new OwnedGamePlayed("Azul", 1, new DateOnly(2026, 1, 5), true)],
            k.Played);
        Assert.Equal(3, k.Owned);
    }

    [Fact]
    public void In_demand_adds_vote_points_while_offered_to_the_other_members_who_want_it()
    {
        var k = StatsCalculator.Collection(History(), Collections(), P[1], 2026);
        Assert.Equal(["Azul", "Brass", "Everdell"], k.InDemand.Select(d => d.Name));
        Assert.Equal((3, 2, 5), (k.InDemand[0].VotePoints, k.InDemand[0].WantToPlay, k.InDemand[0].Demand));
        Assert.Equal(["Person 2", "Person 4"], k.InDemand[0].WantedBy);
        // P1's own want-to-play mark on Brass is not demand.
        Assert.Equal((5, 0), (k.InDemand[1].VotePoints, k.InDemand[1].WantToPlay));
    }

    [Fact]
    public void Never_played_here_lists_owned_games_with_no_table_ever_and_the_tip_names_them()
    {
        var k = StatsCalculator.Collection(History(), Collections(), P[1], 2025);
        Assert.Equal([new OwnedGameNeverPlayed("Everdell", 1)], k.NeverPlayed);
        Assert.Equal("2 people want to play Azul and you own it. Everdell has never had a table here and 1 person wants to play it.", k.BringNext);
        // 2025 had no votes: Azul's demand is its want-to-play marks only, and only Azul ran.
        Assert.Equal(0, k.InDemand[0].VotePoints);
        Assert.Equal(["Azul"], k.Played.Select(p => p.Name));
    }

    [Fact]
    public void A_member_with_no_BGG_username_gets_the_empty_state_and_one_with_an_empty_shelf_gets_nothing_to_bring()
    {
        Assert.True(StatsCalculator.Collection(History(), Collections(), P[5], null).NoBggUsername);
        var empty = StatsCalculator.Collection(History(), Collections(), P[2], null);
        Assert.False(empty.NoBggUsername);
        Assert.Null(empty.BringNext);
        Assert.Empty(empty.Played);
    }
}
