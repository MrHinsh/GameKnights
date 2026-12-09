using GameKnights.Seating.Contracts;
using GameKnights.Seating.PlacementRules.KeepApart;
using GameKnights.Seating.PlacementRules.NeedsATeachAtTeachingTables;
using GameKnights.Seating.PlacementRules.NewcomersAtTeachingTables;
using GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.Stv;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>Each placement rule on its own, and Borda and STV honouring hard rules (FR-043 to FR-046a; T157 to T164).</summary>
public class PlacementRuleTests
{
    private static readonly GameId Heavy = GameId.New(), Light = GameId.New();
    private static readonly PersonId Host1 = PersonId.New(), Host2 = PersonId.New(), Ann = PersonId.New(), Ben = PersonId.New(), Cat = PersonId.New();

    private static PlacementSnapshot Snapshot(
        IEnumerable<PersonId>? newcomers = null, IEnumerable<VoterBallot>? ballots = null, string? settings = null, string? data = null, string rule = "") =>
        new(
            (newcomers ?? []).ToHashSet(),
            (ballots ?? []).ToDictionary(b => b.Voter),
            new Dictionary<string, string?> { [rule] = settings },
            new Dictionary<string, string?> { [rule] = data });

    private static string Pair(PersonId a, PersonId b) =>
        $"{{\"pairs\":[{{\"id\":\"{Guid.NewGuid()}\",\"personA\":\"{a.Value}\",\"personB\":\"{b.Value}\"}}]}}";

    [Fact]
    public void Keep_apart_blocks_a_seat_next_to_the_other_person_and_names_no_one_in_the_neutral_reason()
    {
        var rule = new KeepApart();
        var snapshot = Snapshot(data: Pair(Ann, Ben), rule: rule.Name);

        var check = rule.Check(Ann, new PlacementTable(Light, Host1, 1.5m, false, [Ben]), snapshot);

        Assert.Equal(PlacementVerdict.Block, check.Verdict);
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ann, new PlacementTable(Light, Host1, 1.5m, false, [Cat]), snapshot).Verdict);
        Assert.Equal(PlacementVerdict.Block, rule.Check(Ann, new PlacementTable(Light, Ben, 1.5m, false, []), snapshot).Verdict);
        Assert.DoesNotContain("Ben", check.NeutralReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Newcomers_are_kept_off_heavy_games_they_did_not_rank_at_the_clubs_limit()
    {
        var rule = new NewcomersOffHeavyGames();
        var heavy = new PlacementTable(Heavy, Host1, 3.4m, false, []);

        Assert.Equal(PlacementVerdict.Block, rule.Check(Ann, heavy, Snapshot([Ann], rule: rule.Name)).Verdict);
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ben, heavy, Snapshot([Ann], rule: rule.Name)).Verdict);
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ann, heavy, Snapshot([Ann], [new VoterBallot(Ann, [Heavy], [])], rule: rule.Name)).Verdict);
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ann, heavy, Snapshot([Ann], settings: "{\"weightLimit\":3.5}", rule: rule.Name)).Verdict);
    }

    [Fact]
    public void Newcomers_are_preferred_at_teaching_tables_unless_they_answered_for_the_game()
    {
        var rule = new NewcomersAtTeachingTables();
        var teaching = new PlacementTable(Light, Host1, 2m, true, []);

        Assert.Equal(PlacementVerdict.Prefer, rule.Check(Ann, teaching, Snapshot([Ann])).Verdict);
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ann, teaching with { WillingToTeach = false }, Snapshot([Ann])).Verdict);
        var knows = new VoterBallot(Ann, [Light], [], new Dictionary<GameId, bool> { [Light] = false });
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ann, teaching, Snapshot([Ann], [knows])).Verdict);
    }

    [Fact]
    public void Players_who_need_a_teach_are_preferred_where_the_host_will_teach()
    {
        var rule = new NeedsATeachAtTeachingTables();
        var needs = new VoterBallot(Ann, [Light], [], new Dictionary<GameId, bool> { [Light] = true });

        Assert.Equal(PlacementVerdict.Prefer, rule.Check(Ann, new PlacementTable(Light, Host1, 2m, true, []), Snapshot(ballots: [needs])).Verdict);
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ann, new PlacementTable(Light, Host1, 2m, false, []), Snapshot(ballots: [needs])).Verdict);
        Assert.Equal(PlacementVerdict.Allow, rule.Check(Ben, new PlacementTable(Light, Host1, 2m, true, []), Snapshot(ballots: [needs])).Verdict);
    }

    /// <summary>Rules for the strategies: Ann and Ben are kept apart.</summary>
    private sealed class KeepAnnFromBen : IPlacementRules
    {
        public IReadOnlyList<PlacementResult> Check(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated)
        {
            var at = seated.Append(host).ToHashSet();
            return (person == Ann && at.Contains(Ben)) || (person == Ben && at.Contains(Ann))
                ? [new PlacementResult("KeepApart", PlacementRuleKind.Hard, PlacementVerdict.Block, "Kept apart", "A rule")]
                : [];
        }

        public int Preference(PersonId person, GameId game, PersonId host, IReadOnlyList<PersonId> seated) => 0;
    }

    private static TableBuildingInput Input() => new(
        [new(Guid.NewGuid(), Heavy, Host1, 2, 4, false), new(Guid.NewGuid(), Light, Host2, 2, 4, false)],
        [new VoterBallot(Ann, [Heavy, Light], []), new VoterBallot(Ben, [Heavy, Light], []), new VoterBallot(Cat, [Light, Heavy], [])],
        [Host1, Host2, Ann, Ben, Cat],
        [],
        null,
        new PointsPerRank(),
        Rules: new KeepAnnFromBen());

    [Fact]
    public void Borda_never_seats_a_kept_apart_pair_together()
    {
        var proposal = new Borda().Propose(Input());

        Assert.DoesNotContain(proposal.Tables, t => t.Seats.Contains(Ann) && t.Seats.Contains(Ben));
        Assert.Contains(proposal.Tables, t => t.Seats.Contains(Ann));
        Assert.Contains(proposal.Tables, t => t.Seats.Contains(Ben));
    }

    [Fact]
    public void Stv_never_seats_a_kept_apart_pair_together()
    {
        var proposal = new Stv().Propose(Input());

        Assert.DoesNotContain(proposal.Tables, t => t.Seats.Contains(Ann) && t.Seats.Contains(Ben));
    }
}
