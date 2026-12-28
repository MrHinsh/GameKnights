using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Stats.Application;
using GameKnights.Stats.Contracts;
using GameKnights.Stats.Domain;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Stats;

/// <summary>
/// Each stat of board 34 (T249) against a small seeded history of three nights: two in 2026 and one in 2025, with
/// known tables, sign-ups, offers and ballots.
/// </summary>
[Trait("Category", "Unit")]
public class StatsCalculatorTests
{
    private static readonly GameId A = new(Guid.Parse("00000000-0000-0000-0000-00000000000a"));
    private static readonly GameId B = new(Guid.Parse("00000000-0000-0000-0000-00000000000b"));
    private static readonly GameId C = new(Guid.Parse("00000000-0000-0000-0000-00000000000c"));
    private static readonly GameId D = new(Guid.Parse("00000000-0000-0000-0000-00000000000d"));
    private static readonly PersonId[] P = [.. Enumerable.Range(0, 7).Select(i => new PersonId(new Guid(i, 0, 0, new byte[8])))];

    /// <summary>
    /// 1 Dec 2025: A hosted by P1 with P2 and P3 (P1 willing to teach); B hosted by P4 with P5; D offered by P4, not run.
    /// 5 Jan 2026: A hosted by P1, who is also listed in its seats, with P2 and P5; C hosted by P3 with P4; D offered by P2, not run; P6 signed up only.
    /// 12 Jan 2026: A hosted by P2 with P3.
    /// </summary>
    private static ClubHistory History() => new(
        [
            new HeldNight(GameNightId.New(), new DateOnly(2025, 12, 1),
                [new PlayedTable(A, P[1], [P[2], P[3]]), new PlayedTable(B, P[4], [P[5]])],
                [P[1], P[2], P[3], P[4], P[5]],
                [new Offer(A, P[1]), new Offer(B, P[4]), new Offer(D, P[4])],
                [new Vote(P[2], [A, B, D]), new Vote(P[3], [B, A]), new Vote(P[5], [D, B, A])]),
            new HeldNight(GameNightId.New(), new DateOnly(2026, 1, 5),
                [new PlayedTable(A, P[1], [P[1], P[2], P[5]]), new PlayedTable(C, P[3], [P[4]])],
                [P[1], P[2], P[3], P[4], P[5], P[6]],
                [new Offer(A, P[1]), new Offer(C, P[3]), new Offer(D, P[2])],
                [new Vote(P[2], [D, A]), new Vote(P[4], [C]), new Vote(P[5], [A])]),
            new HeldNight(GameNightId.New(), new DateOnly(2026, 1, 12),
                [new PlayedTable(A, P[2], [P[3]])],
                [P[2], P[3]],
                [new Offer(A, P[2])],
                []),
        ],
        new Dictionary<GameId, GameFacts> { [A] = new("Azul", 2.0m), [B] = new("Brass", 3.0m), [C] = new("Codenames", 1.0m), [D] = new("Dune", 3.5m) },
        P.Skip(1).Select((p, i) => (p, $"Person {i + 1}")).ToDictionary(x => x.p, x => x.Item2));

    private static IEnumerable<(string, int)> Rows(IEnumerable<NamedCount> rows) => rows.Select(r => (r.Name, r.Value));

    [Fact]
    public void The_club_counts_nights_plays_unique_games_and_tables_a_night()
    {
        var c = StatsCalculator.Club(History(), null);
        Assert.Equal((3, 5, 3, 1.7m), (c.Nights, c.Plays, c.UniqueGames, c.TablesPerNight));
        Assert.Equal("all", c.Period);
    }

    [Fact]
    public void Most_played_most_wanted_most_nominated_and_never_run()
    {
        var c = StatsCalculator.Club(History(), null);
        Assert.Equal([("Azul", 3), ("Brass", 1), ("Codenames", 1)], Rows(c.MostPlayed));
        // 3 points for a 1st choice, 2 for a 2nd, 1 for a 3rd.
        Assert.Equal([("Azul", 11), ("Brass", 7), ("Dune", 7), ("Codenames", 3)], Rows(c.MostWanted));
        Assert.Equal([("Azul", 3), ("Dune", 2), ("Brass", 1), ("Codenames", 1)], Rows(c.MostNominated));
        // Never run is ranked and valued by vote points, not by times nominated.
        Assert.Equal([("Dune", 7)], Rows(c.NeverRun));
    }

    [Fact]
    public void Never_run_ranks_by_vote_points_and_leaves_out_games_that_ran()
    {
        // B (Brass) is nominated three times with 1 point each; C (Codenames) once with 3 points; A (Azul) ran.
        var h = new ClubHistory(
            [
                new HeldNight(GameNightId.New(), new DateOnly(2026, 2, 1),
                    [new PlayedTable(A, P[1], [P[2]])],
                    [P[1], P[2], P[3]],
                    [new Offer(A, P[1]), new Offer(B, P[2]), new Offer(C, P[3])],
                    [new Vote(P[2], [C, A, B]), new Vote(P[3], [A, D])]),
                new HeldNight(GameNightId.New(), new DateOnly(2026, 2, 8), [], [P[2]], [new Offer(B, P[2])], []),
                new HeldNight(GameNightId.New(), new DateOnly(2026, 2, 15), [], [P[2]], [new Offer(B, P[2])], []),
            ],
            new Dictionary<GameId, GameFacts> { [A] = new("Azul", 2.0m), [B] = new("Brass", 3.0m), [C] = new("Codenames", 1.0m), [D] = new("Dune", 3.5m) },
            P.Skip(1).Select((p, i) => (p, $"Person {i + 1}")).ToDictionary(x => x.p, x => x.Item2));

        var c = StatsCalculator.Club(h, null);
        Assert.Equal([("Brass", 3), ("Codenames", 1)], Rows(c.MostNominated.Where(r => r.Name != "Azul")));
        Assert.Equal([("Codenames", 3), ("Brass", 1)], Rows(c.NeverRun));
    }

    [Fact]
    public void Hidden_gems_are_offered_games_with_points_that_rarely_run()
    {
        var gem = Assert.Single(StatsCalculator.Club(History(), null).HiddenGems);
        Assert.Equal(new HiddenGem("Dune", 3.5m, 0), gem);
    }

    [Fact]
    public void Got_their_pick_counts_each_seated_voter_by_the_choice_they_sat_at()
    {
        // 1 Dec: P2 at A (1st), P3 at A (2nd), P5 at B (2nd). 5 Jan: P2 at A (2nd), P4 at C (1st), P5 at A (1st).
        var picks = StatsCalculator.Club(History(), null).Picks;
        Assert.Equal(new PickShares(6, 3, 3, 0, 0), picks);
        Assert.Equal((50, 50, 0, 0), (picks.FirstPct, picks.SecondPct, picks.ThirdPct, picks.NonePct));

        // A voter seated at none of their three counts as none; a voter not seated is left out.
        var h = History();
        var night = h.Nights[2] with { Votes = [new Vote(P[3], [B, C, D]), new Vote(P[6], [A])] };
        var none = StatsCalculator.Club(h with { Nights = [night] }, null).Picks;
        Assert.Equal(new PickShares(1, 0, 0, 0, 1), none);
    }

    [Fact]
    public void Attendance_new_games_weight_hosts_and_streaks()
    {
        var c = StatsCalculator.Club(History(), null);
        Assert.Equal([5, 6, 2], c.Attendance.Select(a => a.People));
        Assert.Equal(3, c.NewGamesCount);
        Assert.Equal(["Codenames", "Azul", "Brass"], c.NewGames);
        Assert.Equal(2.5m, c.WeightByMonth[11].Weight);
        Assert.Equal(1.67m, c.WeightByMonth[0].Weight);
        Assert.Null(c.WeightByMonth[5].Weight);
        Assert.Equal([("Person 1", 2), ("Person 2", 1), ("Person 3", 1), ("Person 4", 1)], Rows(c.TopHosts));
        Assert.Equal(new PlayStreak("Azul", 3, new DateOnly(2025, 12, 1), new DateOnly(2026, 1, 12)), Assert.Single(c.Streaks));
    }

    [Fact]
    public void Top_hosts_lists_five_at_most_and_never_a_bottom()
    {
        var hosts = Enumerable.Range(1, 6).Select(i => new PlayedTable(A, P[i], [])).ToList();
        var h = History() with { Nights = [new HeldNight(GameNightId.New(), new DateOnly(2026, 2, 2), hosts, [], [], [])] };
        Assert.Equal(5, StatsCalculator.Club(h, 2026).TopHosts.Count);
    }

    [Fact]
    public void The_year_filter_counts_only_that_years_nights_and_games_first_run_in_it()
    {
        var y2026 = StatsCalculator.Club(History(), 2026);
        Assert.Equal(("2026", 2, 3, 2), (y2026.Period, y2026.Nights, y2026.Plays, y2026.UniqueGames));
        Assert.Equal(["Codenames"], y2026.NewGames);
        Assert.Equal([("Azul", 2), ("Codenames", 1)], Rows(y2026.MostPlayed));

        var y2025 = StatsCalculator.Club(History(), 2025);
        Assert.Equal((1, 2), (y2025.Nights, y2025.Plays));
        Assert.Equal(["Azul", "Brass"], y2025.NewGames);
        Assert.Empty(y2025.Streaks);

        var me2025 = StatsCalculator.Member(History(), P[2], 2025, 0);
        Assert.Equal((1, 1, 1), (me2025.NightsAttended, me2025.LongestStreak, me2025.GamesPlayed));
    }

    [Fact]
    public void A_hosts_own_stats_count_the_host_once_and_what_they_offered_and_hosted()
    {
        var m = StatsCalculator.Member(History(), P[1], null, 50);
        Assert.Equal((2, 2, 0), (m.NightsAttended, m.LongestStreak, m.CurrentStreak));
        // On 5 January P1 hosts and is in the seats too: one play, not two.
        Assert.Equal((2, 1, 1), (m.GamesPlayed, m.UniqueGames, m.HIndex));
        Assert.Equal((2, 2, 100), (m.Offered, m.OfferedRun, m.HitRatePct));
        Assert.Equal(2, m.Hosted);
        Assert.Equal([("Person 2", 2), ("Person 3", 1), ("Person 5", 1)], Rows(m.PlayedWith));
        Assert.Equal(["Azul"], m.NewGames);
        Assert.Equal(50, m.ClubFirstChoicePct);
        Assert.Equal(0, m.Picks.Seated);
    }

    [Fact]
    public void A_voters_own_stats_streaks_picks_wish_list_and_h_index()
    {
        var m = StatsCalculator.Member(History(), P[2], null, 0);
        Assert.Equal((3, 3, 3), (m.NightsAttended, m.LongestStreak, m.CurrentStreak));
        Assert.Equal((3, 1, 1, 0), (m.GamesPlayed, m.UniqueGames, m.HIndex, m.PlayedFivePlus));
        Assert.Equal(new PickShares(2, 1, 1, 0, 0), m.Picks);
        // Ranked but never played here.
        Assert.Equal([("Dune", 2), ("Brass", 1)], Rows(m.WishList));
        Assert.Equal((2, 1, 50, 1), (m.Offered, m.OfferedRun, m.HitRatePct, m.Hosted));
        Assert.Equal([("Person 1", 2), ("Person 3", 2), ("Person 5", 1)], Rows(m.PlayedWith));

        // H-index: 3 games played at least 3 times each.
        var many = Enumerable.Range(0, 3).SelectMany(_ => new[] { A, B, C }).Select((g, i) =>
            new HeldNight(GameNightId.New(), new DateOnly(2026, 3, 1).AddDays(i), [new PlayedTable(g, P[1], [P[2]])], [], [], [])).ToList();
        Assert.Equal(3, StatsCalculator.Member(History() with { Nights = many }, P[2], null, 0).HIndex);
    }

    [Fact]
    public void Someone_who_signed_up_but_never_sat_counts_the_night_and_breaks_no_streak_they_were_at()
    {
        var m = StatsCalculator.Member(History(), P[6], null, 0);
        Assert.Equal((1, 1, 0, 0), (m.NightsAttended, m.LongestStreak, m.CurrentStreak, m.GamesPlayed));
        Assert.Contains(P[6], StatsCalculator.PeopleIn(History(), 2026));
        Assert.DoesNotContain(P[6], StatsCalculator.PeopleIn(History(), 2025));
    }

    /// <summary>FR-018 (#113): a choice counts as the place it holds: a lone 3rd earns a 3rd's points and, seated there, is a 3rd.</summary>
    [Fact]
    public void A_lone_3rd_is_a_3rd_in_points_and_in_got_their_pick()
    {
        var empty = new GameId(Guid.Empty);
        var h = History();
        // P3 and P5 sit at A: P3's only choice is A as their 3rd, and P5's 1st is empty and A their 2nd.
        var night = h.Nights[0] with { Tables = [new PlayedTable(A, P[1], [P[3], P[5]])], Votes = [new Vote(P[3], [empty, empty, A]), new Vote(P[5], [empty, A, D])] };

        var c = StatsCalculator.Club(h with { Nights = [night] }, null);

        Assert.Equal(new PickShares(2, 0, 1, 1, 0), c.Picks);
        Assert.Equal([("Azul", 3), ("Dune", 1)], Rows(c.MostWanted));
        // An empty place is no wish for a game.
        Assert.Equal([("Dune", 1)], Rows(StatsCalculator.Member(h with { Nights = [night] }, P[5], null, 0).WishList));
    }

    /// <summary>FR-021 (#113): any game is no pick: it adds no points, is no wish, and its person had no pick to get.</summary>
    [Fact]
    public async Task Any_game_is_no_wish_for_a_game_and_no_pick_to_get()
    {
        var (nights, membership) = (new InMemoryGameNights(), new FakeMembership());
        membership.Settings = new ClubSettingsDto("Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15, new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        var held = GameNight.Schedule(new DateOnly(2026, 1, 5), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null);
        nights.Add(held);
        var at = new DateTimeOffset(2026, 1, 4, 12, 0, 0, TimeSpan.Zero);
        foreach (var p in new[] { P[1], P[2], P[3] })
        {
            Assert.True(held.Register(p, Channel.SignedIn, at, false).IsSuccess);
        }

        // P2 will play any game but B, and P3's only choice is A as their 3rd; both sit at A.
        var empty = new GameId(Guid.Empty);
        var ballots = new[]
        {
            new BallotDto(P[2], [], [], [B], Channel.SignedIn, false, at, AnyGame: true),
            new BallotDto(P[3], [A], [], [], Channel.SignedIn, false, at, Places: [empty, empty, A]),
        };
        var clock = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero));
        var h = await new ReadClubHistory(new GameNightQueries(nights, membership, clock), new Tables(new TableDto(1, A, P[1], 2, 4, [P[2], P[3]])), new Ballots(ballots), new Named(), new InMemoryPeople())
            .ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(P[3], Assert.Single(Assert.Single(h.Nights).Votes).Person);
        var club = StatsCalculator.Club(h, null);
        Assert.Equal([("Azul", 1)], Rows(club.MostWanted));
        Assert.Equal(new PickShares(1, 0, 0, 1, 0), club.Picks);
        var theirs = StatsCalculator.Member(h, P[2], null, 0);
        Assert.Equal((1, 1, 0), (theirs.NightsAttended, theirs.GamesPlayed, theirs.Picks.Seated));
        Assert.Empty(theirs.WishList);

        // A vote with nothing in it is counted the same way: nothing they could have got.
        var night = h.Nights[0] with { Votes = [new Vote(P[2], []), new Vote(P[3], [empty, empty, A])] };
        Assert.Equal(club.Picks, StatsCalculator.Club(h with { Nights = [night] }, null).Picks);
    }

    private sealed class Tables(TableDto table) : ISeatingQueries
    {
        public Task<IReadOnlyList<TableDto>?> GetPublishedAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<TableDto>?>([table]);
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<TableDto>>> GetPublishedAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            EachNight.Of(nights, _ => Task.FromResult<IReadOnlyList<TableDto>>([table]));
        public Task<IReadOnlySet<GameNightId>> GetNightsWithPublishedTablesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlySet<GameNightId>>(nights.ToHashSet());
        public Task<PointsPerRank?> GetNightPointsAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Ballots(IReadOnlyList<BallotDto> ballots) : ISelectionQueries
    {
        public Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<OfferedGameDto>>([]);
        public Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(ballots);

        // Not read for the stats.
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PhaseDto>>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetPhasesAsync(n, ct));
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<OfferedGameDto>>> GetOfferedGamesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetOfferedGamesAsync(n, ct));
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<BallotDto>>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetBallotsAsync(n, ct));
        public Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
        public Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => throw new NotSupportedException();
        public Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
        public Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Named : IGameQueries
    {
        public Task<int> CountGamesAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<GameDto?> GetAsync(GameId id, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<GameId, GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, GameDto>>(ids.ToDictionary(g => g, g => new GameDto(g, null, g == A ? "Azul" : "Brass", null, 2, 4, null, 30, 2m, 7m)));
        public Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IEnumerable<GameId> ids, CancellationToken ct) => throw new NotSupportedException();
        public bool FitsTheNight(GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing) => throw new NotSupportedException();
    }
}
