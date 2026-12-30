using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;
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

    public static TheoryData<string> EveryRule => new(Rules.Select(r => r.Name));

    private static readonly IPlacementRule[] Rules =
        [new KeepApart(), new NewcomersOffHeavyGames(), new NewcomersAtTeachingTables(), new NeedsATeachAtTeachingTables()];

    [Theory]
    [MemberData(nameof(EveryRule))]
    public void A_rule_given_only_what_it_says_it_needs_answers_as_it_does_given_everything(string name)
    {
        var rule = Rules.Single(r => r.Name == name);
        VoterBallot[][] ballots = [[], [new VoterBallot(Ann, [Heavy], [])], [new VoterBallot(Ann, [], [], new Dictionary<GameId, bool> { [Heavy] = true })]];
        var said = new HashSet<PlacementVerdict>();
        foreach (var voted in ballots)
        {
            foreach (var teaches in new[] { true, false })
            {
                var everything = Snapshot([Ann], voted, data: Pair(Ann, Ben), rule: name);
                var needed = rule.Needs.HasFlag(PlacementRuleNeeds.Newcomers) ? everything : everything with { Newcomers = new HashSet<PersonId>() };
                var table = new PlacementTable(Heavy, Host1, 3.4m, teaches, [Ben]);

                var answer = rule.Check(Ann, table, everything);
                Assert.Equal(answer, rule.Check(Ann, rule.Needs.HasFlag(PlacementRuleNeeds.Weights) ? table : table with { Weight = 0 }, needed));
                said.Add(answer.Verdict);
            }
        }

        // The seats tried make every rule speak, so the comparison is not of silence with silence.
        Assert.Contains(said, v => v != PlacementVerdict.Allow);
    }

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

/// <summary>
/// #55 WP1 (research.md R6): one place decides stored versus live newcomers. Worked out now is exactly today's rule
/// (marks, the first nights with the limit now, less those marked not new); a proposal's stored set wins when given.
/// </summary>
public class NewcomersSplitTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly Settings _settings = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New(), _ann = PersonId.New(), _ben = PersonId.New(), _cat = PersonId.New();
    private readonly ManagePlacementRules _rules;
    private readonly GameNightId _night;

    public NewcomersSplitTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 0, 15, new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        // The newcomer nights are Seating's own (#117).
        _settings.SetAsync("club:newcomer-nights", "1", TestContext.Current.CancellationToken).GetAwaiter().GetResult();
        var night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null);
        _nights.Add(night);
        _night = night.Id;
        foreach (var p in new[] { _ann, _ben })
        {
            night.Register(p, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);
        }

        _membership.Marks[_cat] = true;
        _membership.Marks[_ben] = false;
        _rules = new ManagePlacementRules(_settings, _membership, new GameNightQueries(_nights, _membership, _clock), new InMemorySelection(), new OfferedGameWeights(new NoGames()),
            new OptionRegistry<IPlacementRule>([new GameKnights.Seating.PlacementRules.KeepApart.KeepApart()]), _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Worked_out_now_is_todays_rule()
    {
        var computed = await _rules.ComputeNewcomersAsync(_night, Ct);
        Assert.Equal((await _rules.GetNewcomersAsync(_night, Ct)).ToHashSet(), computed.ToHashSet());
        Assert.Equal(new HashSet<PersonId> { _ann, _cat }, computed.ToHashSet());
    }

    [Fact]
    public async Task A_stored_set_wins_and_none_stored_works_it_out_now()
    {
        var stored = new ProposalRuleData([], [_ben]);
        Assert.Equal([_ben], await _rules.NewcomersForAsync(_night, stored, Ct));
        Assert.Equal((await _rules.ComputeNewcomersAsync(_night, Ct)).ToHashSet(), (await _rules.NewcomersForAsync(_night, null, Ct)).ToHashSet());
    }

    [Fact]
    public async Task The_rule_data_a_proposal_keeps_is_the_pairs_and_the_newcomers_now()
    {
        var pairs = (await _rules.AddPairAsync(_ann, _cat, _organiser, Ct)).Value!;
        var data = await _rules.RuleDataAsync(_night, Ct);
        Assert.Equal(pairs, data.KeepApart);
        Assert.Equal(new HashSet<PersonId> { _ann, _cat }, data.Newcomers.ToHashSet());
    }

    private sealed class Settings : IPlacementSettingsRepository
    {
        private readonly Dictionary<string, string> _all = [];
        public IOutbox Outbox { get; } = new ListOutbox();
        public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => change();
        public Task<IReadOnlyDictionary<string, string>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>(_all));
        public Task SetAsync(string key, string? value, CancellationToken ct)
        {
            if (value is null)
            {
                _all.Remove(key);
            }
            else
            {
                _all[key] = value;
            }

            return Task.CompletedTask;
        }

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class NoGames : GameKnights.Library.Contracts.IGameQueries
    {
        public Task<int> CountGamesAsync(CancellationToken ct) => Task.FromResult(0);
        public Task<GameKnights.Library.Contracts.GameDto?> GetAsync(GameId id, CancellationToken ct) => Task.FromResult<GameKnights.Library.Contracts.GameDto?>(null);
        public Task<IReadOnlyDictionary<GameId, GameKnights.Library.Contracts.GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, GameKnights.Library.Contracts.GameDto>>(new Dictionary<GameId, GameKnights.Library.Contracts.GameDto>());
        public Task<IReadOnlyDictionary<GameId, string>> GetNamesAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, string>>(new Dictionary<GameId, string>());
        public Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, decimal>>(new Dictionary<GameId, decimal>());
        public bool FitsTheNight(GameKnights.Library.Contracts.GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing) => true;
    }
}
