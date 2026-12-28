using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.Seating.PlacementRules.KeepApart;
using GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.ByHand;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Seating;

/// <summary>
/// The organiser's placement rules end to end in Seating (FR-043 to FR-046a): organisers only, choices and
/// order kept, a night's own list, Borda honouring them, and an organiser's override kept with its warning and audited.
/// </summary>
public class PlacementOverrideTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeSelection _selection = new();
    private readonly Plans _plans = new();
    private readonly Settings _settings = new();
    private readonly Games _library = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New(), _rachel = PersonId.New(), _duncan = PersonId.New(), _ann = PersonId.New(), _ben = PersonId.New();
    private readonly GameId _ark = GameId.New(), _azul = GameId.New();
    private readonly ManagePlacementRules _rules;
    private readonly ArrangeSeating _seating;
    private readonly GameNightId _night;

    public PlacementOverrideTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _membership.Settings = new ClubSettingsDto(
            "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 0, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
        var night = GameNight.Schedule(new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null);
        _nights.Add(night);
        _night = night.Id;
        foreach (var p in new[] { _rachel, _duncan, _ann, _ben })
        {
            night.Register(p, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);
        }

        _selection.Offered =
        [
            new OfferedGameDto(_ark, [new OfferedHostDto(Guid.NewGuid(), _rachel, false, 2, 4, [])], 2),
            new OfferedGameDto(_azul, [new OfferedHostDto(Guid.NewGuid(), _duncan, false, 2, 4, [])], 1),
        ];
        _selection.Ballots =
        [
            new BallotDto(_ann, [_ark, _azul], [], [], Channel.OpenLink, false, _clock.GetUtcNow()),
            new BallotDto(_ben, [_ark, _azul], [], [], Channel.OpenLink, false, _clock.GetUtcNow()),
        ];
        var registry = new OptionRegistry<IPlacementRule>([new KeepApart(), new NewcomersOffHeavyGames(), new GameKnights.Seating.PlacementRules.NeedsATeachAtTeachingTables.NeedsATeachAtTeachingTables()]);
        var queries = new GameNightQueries(_nights, _membership, _clock);
        _rules = new ManagePlacementRules(_settings, _membership, queries, _selection, new OfferedGameWeights(_library), registry, _clock);
        var options = new SeatingOptions(
            new OptionRegistry<ITableBuildingStrategy>([new ByHand(), new Borda()]));
        _seating = new ArrangeSeating(_plans, _membership, queries, _selection, options, _clock, _rules, ruleData: _rules);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_organisers_change_rules_and_the_order_and_choices_are_kept_and_audited()
    {
        Assert.Equal("organisers-only", (await _rules.ChooseAsync([new("KeepApart", true)], _ann, Ct)).Refusal!.Code);

        var list = (await _rules.ChooseAsync([new("NewcomersOffHeavyGames", true), new("KeepApart", false)], _organiser, Ct)).Value!;

        // Fairness is not built, so it is not shown (NM-16); turning it on is still refused.
        Assert.Equal(["NewcomersOffHeavyGames", "KeepApart", "NeedsATeachAtTeachingTables"], list.Select(r => r.Name));
        Assert.True(list[0].On);
        Assert.Equal("rule-not-built", (await _rules.ChooseAsync([new("Fairness", true)], _organiser, Ct)).Refusal!.Code);
        Assert.Single(_settings.Events.Events.OfType<PlacementRulesChanged>());
    }

    [Fact]
    public async Task A_night_can_have_its_own_rules_and_go_back_to_the_clubs()
    {
        await _rules.ChooseAsync([new("KeepApart", true)], _organiser, Ct);

        var own = (await _rules.SetNightAsync(_night, [new("KeepApart", false)], _organiser, Ct)).Value!;
        Assert.False(own.Single(r => r.Name == "KeepApart").On);

        var back = (await _rules.SetNightAsync(_night, null, _organiser, Ct)).Value!;
        Assert.True(back.Single(r => r.Name == "KeepApart").On);
    }

    // Policies at three levels (T222, NM-16): the club's, a series' and a night's.

    private Task OpenNight(GameNightId night, Guid? series) =>
        new RecordNightSeries(_settings).HandleAsync(
            new GameKnights.GameNights.Contracts.GameNightOpened(night, new DateOnly(2026, 12, 14), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null, null, series)
            { OccurredAt = _clock.GetUtcNow() }, Ct);

    private static async Task<bool> KeepApartOn(Task<Result<IReadOnlyList<PlacementRuleDto>>> list) =>
        (await list).Value!.Single(r => r.Name == "KeepApart").On;

    [Fact]
    public async Task The_clubs_table_teach_policy_is_the_default_for_every_night_that_does_not_differ()
    {
        // T221: the club's policies set whether Players who need a teach at teaching tables is on.
        static async Task<PlacementRuleDto> Teach(Task<Result<IReadOnlyList<PlacementRuleDto>>> list) =>
            (await list).Value!.Single(r => r.Name == "NeedsATeachAtTeachingTables");

        await _rules.ChooseAsync([new("NeedsATeachAtTeachingTables", true)], _organiser, Ct);
        var on = await Teach(_rules.GetNightAsync(_night, _organiser, Ct));
        Assert.True(on.On);
        Assert.Equal(PolicyFeature.Teaching, on.Feature);

        await _rules.ChooseAsync([new("NeedsATeachAtTeachingTables", false)], _organiser, Ct);
        Assert.False((await Teach(_rules.GetNightAsync(_night, _organiser, Ct))).On);
    }

    [Fact]
    public async Task A_hosts_table_teach_switch_overrides_the_clubs_policy_for_their_table_only()
    {
        // T221 (M107): Ann needs a teach for Ark and Azul; both hosts are willing to teach.
        Guid arkNomination = Guid.NewGuid(), azulNomination = Guid.NewGuid();
        OfferedGameDto[] Offered(bool? arkSwitch, bool? azulSwitch) =>
        [
            new(_ark, [new OfferedHostDto(arkNomination, _rachel, false, 2, 4, [], TeachingChoice.WillingToTeach, null, arkSwitch)], 2),
            new(_azul, [new OfferedHostDto(azulNomination, _duncan, false, 2, 4, [], TeachingChoice.WillingToTeach, null, azulSwitch)], 1),
        ];
        VoterBallot[] ballots = [new(_ann, [_ark, _azul], [], new Dictionary<GameId, bool> { [_ark] = true, [_azul] = true })];

        // The club's policy is off: only the table whose host turned table teach on prefers Ann.
        await _rules.ChooseAsync([new("NeedsATeachAtTeachingTables", false)], _organiser, Ct);
        Assert.False(await _rules.TableTeachByDefaultAsync(_night, Ct));
        _selection.Offered = Offered(true, null);
        var night = await _rules.ForNightAsync(_night, ballots, Ct);
        Assert.True(night.Preference(_ann, _ark, _rachel, []) > 0);
        Assert.Equal(0, night.Preference(_ann, _azul, _duncan, []));

        // The club's policy is on: a host who turned it off for their table is left out; the other table follows the club.
        await _rules.ChooseAsync([new("NeedsATeachAtTeachingTables", true)], _organiser, Ct);
        Assert.True(await _rules.TableTeachByDefaultAsync(_night, Ct));
        _selection.Offered = Offered(false, null);
        night = await _rules.ForNightAsync(_night, ballots, Ct);
        Assert.Equal(0, night.Preference(_ann, _ark, _rachel, []));
        Assert.True(night.Preference(_ann, _azul, _duncan, []) > 0);
    }

    [Fact]
    public async Task A_series_with_no_list_of_its_own_takes_the_clubs()
    {
        var series = Guid.NewGuid();
        await _rules.ChooseAsync([new("KeepApart", true)], _organiser, Ct);

        Assert.True(await KeepApartOn(_rules.GetSeriesAsync(series, _organiser, Ct)));
        await _rules.ChooseAsync([new("KeepApart", false)], _organiser, Ct);
        Assert.False(await KeepApartOn(_rules.GetSeriesAsync(series, _organiser, Ct)));
    }

    [Fact]
    public async Task A_night_with_no_list_of_its_own_takes_its_series()
    {
        var series = Guid.NewGuid();
        await _rules.ChooseAsync([new("KeepApart", false)], _organiser, Ct);
        await _rules.SetSeriesAsync(series, [new("KeepApart", true)], _organiser, Ct);

        var night = GameNightId.New();
        await OpenNight(night, series);

        Assert.True(await KeepApartOn(_rules.GetNightAsync(_night, _organiser, Ct)) == false);
        Assert.True(PolicyLevels.Night(await _settings.GetAllAsync(Ct), night)!.Contains("\"on\":true", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_change_to_the_club_reaches_the_series_and_nights_that_follow_it_and_no_others()
    {
        Guid following = Guid.NewGuid(), differing = Guid.NewGuid();
        await _rules.SetSeriesAsync(differing, [new("KeepApart", false)], _organiser, Ct);

        await _rules.ChooseAsync([new("KeepApart", true)], _organiser, Ct);
        GameNightId fromFollowing = GameNightId.New(), fromDiffering = GameNightId.New();
        await OpenNight(fromFollowing, following);
        await OpenNight(fromDiffering, differing);

        Assert.True(await KeepApartOn(_rules.GetSeriesAsync(following, _organiser, Ct)));
        Assert.False(await KeepApartOn(_rules.GetSeriesAsync(differing, _organiser, Ct)));
        var stored = await _settings.GetAllAsync(Ct);
        Assert.Contains("\"on\":true", PolicyLevels.Night(stored, fromFollowing), StringComparison.Ordinal);
        Assert.Contains("\"on\":false", PolicyLevels.Night(stored, fromDiffering), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_club_or_series_change_after_a_night_opens_leaves_that_night_unchanged()
    {
        var series = Guid.NewGuid();
        await _rules.ChooseAsync([new("KeepApart", true), new("NewcomersOffHeavyGames", true)], _organiser, Ct);
        await _rules.SetSettingsAsync("NewcomersOffHeavyGames", "{\"weightLimit\":3.0}", _organiser, Ct);
        await OpenNight(_night, series);

        await _rules.ChooseAsync([new("KeepApart", false), new("NewcomersOffHeavyGames", true)], _organiser, Ct);
        await _rules.SetSettingsAsync("NewcomersOffHeavyGames", "{\"weightLimit\":2.0}", _organiser, Ct);
        await _rules.SetSeriesAsync(series, [new("KeepApart", false)], _organiser, Ct);
        await OpenNight(_night, Guid.NewGuid()); // announced again: it keeps what it froze

        var night = (await _rules.GetNightAsync(_night, _organiser, Ct)).Value!;
        Assert.True(night.Single(r => r.Name == "KeepApart").On);
        Assert.Contains("3", night.Single(r => r.Name == "NewcomersOffHeavyGames").Settings, StringComparison.Ordinal);
        // A night not yet open still follows the club.
        Assert.Contains("\"name\":\"KeepApart\",\"on\":false", PolicyLevels.Night(await _settings.GetAllAsync(Ct), GameNightId.New()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"weightLimit\":99}")]
    [InlineData("{\"weightLimit\":-1}")]
    [InlineData("null")]
    public async Task A_weight_limit_no_game_can_have_is_refused_for_the_club_a_series_and_a_night(string settings)
    {
        await OpenNight(_night, null);
        List<PlacementRuleChoice> choices = [new("NewcomersOffHeavyGames", true, settings)];

        Assert.Equal("settings-invalid", (await _rules.SetSettingsAsync("NewcomersOffHeavyGames", settings, _organiser, Ct)).Refusal?.Code);
        Assert.Equal("settings-invalid", (await _rules.SetSeriesAsync(Guid.NewGuid(), choices, _organiser, Ct)).Refusal?.Code);
        Assert.Equal("settings-invalid", (await _rules.SetNightAsync(_night, choices, _organiser, Ct)).Refusal?.Code);
    }

    [Fact]
    public async Task An_organisers_change_to_an_open_night_applies_with_the_clubs_order_and_its_own_settings()
    {
        await _rules.ChooseAsync([new("KeepApart", true), new("NewcomersOffHeavyGames", true)], _organiser, Ct);
        await OpenNight(_night, null);

        var changed = (await _rules.SetNightAsync(_night,
            [new("NewcomersOffHeavyGames", true, "{\"weightLimit\":2.5}"), new("KeepApart", false)], _organiser, Ct)).Value!;

        Assert.False(changed.Single(r => r.Name == "KeepApart").On);
        Assert.Equal(["KeepApart", "NewcomersOffHeavyGames"], changed.Take(2).Select(r => r.Name));
        var heavy = changed.Single(r => r.Name == "NewcomersOffHeavyGames");
        Assert.Contains("2.5", heavy.Settings, StringComparison.Ordinal);
        Assert.True(heavy.ParentOn);
        Assert.True(changed.Single(r => r.Name == "KeepApart").ParentOn);
        Assert.Contains(_settings.Events.Events.OfType<PlacementRulesChanged>(), e => e.Subject == _night.ToString());
    }

    [Fact]
    public async Task A_night_and_a_series_go_back_to_their_parents_list_as_it_is_now()
    {
        var series = Guid.NewGuid();
        await _rules.ChooseAsync([new("KeepApart", false)], _organiser, Ct);
        await _rules.SetSeriesAsync(series, [new("KeepApart", true)], _organiser, Ct);
        var night = GameNightId.New();
        await OpenNight(night, series);
        _nights.Add(GameNight.Schedule(new DateOnly(2026, 12, 14), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null));

        // The night differs, then goes back: it takes the series' list as it is now.
        await _settings.SetAsync(PolicyLevels.NightKey(night), "[{\"name\":\"KeepApart\",\"on\":false}]", Ct);
        Assert.True(PolicyLevels.NightDiffers(await _settings.GetAllAsync(Ct), night));
        foreach (var (key, value) in PolicyLevels.NightBackToParent(await _settings.GetAllAsync(Ct), night))
        {
            await _settings.SetAsync(key, value, Ct);
        }

        Assert.False(PolicyLevels.NightDiffers(await _settings.GetAllAsync(Ct), night));
        Assert.Contains("\"on\":true", PolicyLevels.Night(await _settings.GetAllAsync(Ct), night), StringComparison.Ordinal);

        // The series goes back to the club's.
        await _rules.SetSeriesAsync(series, null, _organiser, Ct);
        Assert.False(PolicyLevels.SeriesDiffers(await _settings.GetAllAsync(Ct), series));
        Assert.False(await KeepApartOn(_rules.GetSeriesAsync(series, _organiser, Ct)));
        Assert.Contains(_settings.Events.Events.OfType<PlacementRulesChanged>(), e => e.Subject == $"series/{series}");
    }

    [Fact]
    public async Task Only_policies_for_features_the_club_has_set_up_are_listed_and_any_that_is_on()
    {
        await _settings.SetAsync("club:newcomer-nights", "0", Ct); // Seating's own (#117)

        var list = (await _rules.GetAsync(_organiser, Ct)).Value!;
        Assert.DoesNotContain(list, r => r.Feature == PolicyFeature.Newcomers);
        Assert.Contains(list, r => r.Name == "KeepApart" && r.Feature == PolicyFeature.KeepApart);

        // On, it shows whatever its feature: nothing on is ever hidden.
        list = (await _rules.ChooseAsync([new("NewcomersOffHeavyGames", true)], _organiser, Ct)).Value!;
        Assert.Contains(list, r => r.Name == "NewcomersOffHeavyGames");

        // The newcomers group shows when the club counts newcomer nights (FR-044a), not because someone is marked new.
        await _rules.ChooseAsync([new("NewcomersOffHeavyGames", false)], _organiser, Ct);
        await _membership.SetAsync(_ann, true, _organiser, Ct);
        Assert.DoesNotContain((await _rules.GetAsync(_organiser, Ct)).Value!, r => r.Name == "NewcomersOffHeavyGames");
        await _settings.SetAsync("club:newcomer-nights", "1", Ct); // Seating's own (#117)
        Assert.Contains((await _rules.GetAsync(_organiser, Ct)).Value!, r => r.Name == "NewcomersOffHeavyGames");
    }

    [Fact]
    public async Task Borda_keeps_a_pair_apart_and_the_organisers_override_keeps_its_warning_and_is_audited()
    {
        await _rules.ChooseAsync([new("KeepApart", true)], _organiser, Ct);
        await _rules.AddPairAsync(_ann, _ben, _organiser, Ct);

        var built = (await _seating.BuildAsync(_night, "Borda", null, _organiser, Ct)).Value!;
        Assert.DoesNotContain(built.Draft, t => t.Seats.Contains(_ann) && t.Seats.Contains(_ben));

        var annTable = built.Draft.First(t => t.Seats.Contains(_ann)).TableNo;
        var moved = (await _seating.SeatAsync(_night, _ben, annTable, _organiser, Ct)).Value!;

        Assert.Contains(moved.Draft, t => t.Seats.Contains(_ann) && t.Seats.Contains(_ben));
        var warning = moved.SeatRules!.First(s => s.PersonId == _ben);
        Assert.Contains(warning.Results, r => r.Rule == "KeepApart" && r.Verdict == PlacementVerdict.Block);
        Assert.Equal("KeepApart", _plans.Events.Events.OfType<SeatChanged>().Last().OverriddenRules);
    }

    [Fact]
    public async Task An_organiser_in_their_first_nights_is_not_flagged_new_but_can_be_marked_by_hand()
    {
        _membership.Roles[_ann] = RoleDto.Organiser;

        Assert.DoesNotContain(_ann, await _rules.GetNewcomersAsync(_night, Ct));
        Assert.Contains(_ben, await _rules.GetNewcomersAsync(_night, Ct));

        await _membership.SetAsync(_ann, true, _organiser, Ct);
        Assert.Contains(_ann, await _rules.GetNewcomersAsync(_night, Ct));
    }

    [Fact]
    public async Task The_draft_is_analysed_with_the_rule_data_as_it_is_now_and_a_kept_proposal_with_what_it_was_built_with()
    {
        // #55 WP1 (FR-005): only a proposal keeps its rule data; the draft reads it live, even while it equals its adopted proposal.
        // A new one per request, as the app's scoped service is: it reads the night's input once per request.
        ArrangeSeating Seating() => new ArrangeSeating(_plans, _membership, new GameNightQueries(_nights, _membership, _clock), _selection,
            new SeatingOptions(new OptionRegistry<ITableBuildingStrategy>([new ByHand(), new Borda()]), new OptionRegistry<ITableAnalysis>([new RuleProbe(_ann, _ben, _ark, _rachel)])),
            _clock, _rules, ruleData: _rules);
        await _rules.SetNightAsync(_night, [new("KeepApart", true)], _organiser, Ct);
        var built = (await Seating().BuildAsync(_night, "Borda", null, _organiser, Ct)).Value!;
        Assert.Equal(0, built.HandChanges);
        await _rules.AddPairAsync(_ann, _ben, _organiser, Ct);

        var drafts = (await Seating().GetAnalysesAsync(_night, _organiser, Ct)).Value!.Drafts;
        Assert.Equal("1", drafts.Single(d => d.ProposalId is null).Analyses.Single().Lines.Single().Value);
        Assert.Equal("0", drafts.Single(d => d.ProposalId is not null).Analyses.Single().Lines.Single().Value);
    }

    /// <summary>One request's Seating, as the app's scope makes it: it and the placement rules share the weights read.</summary>
    private ArrangeSeating Request(params ITableBuildingStrategy[] strategies)
    {
        var queries = new GameNightQueries(_nights, _membership, _clock);
        var weights = new OfferedGameWeights(_library);
        var rules = new ManagePlacementRules(_settings, _membership, queries, _selection, weights,
            new OptionRegistry<IPlacementRule>([new KeepApart(), new NewcomersOffHeavyGames()]), _clock);
        return new(_plans, _membership, queries, _selection, new SeatingOptions(new OptionRegistry<ITableBuildingStrategy>([new ByHand(), new Borda(), .. strategies])),
            _clock, rules, ruleData: rules, gameWeights: weights);
    }

    private BallotDto AnyGame(PersonId who, PreferredComplexity? heavy) =>
        new(who, [], [], [], Channel.OpenLink, false, _clock.GetUtcNow(), AnyGame: true, PreferredComplexity: heavy);

    [Fact]
    public async Task Only_building_tables_for_someone_who_said_how_heavy_reads_the_weights()
    {
        await _rules.ChooseAsync([new("KeepApart", true)], _organiser, Ct);
        // Nobody on any game said how heavy.
        _selection.Ballots = [.. _selection.Ballots.Take(1), AnyGame(_ben, null)];
        Assert.True((await Request().BuildAsync(_night, "Borda", null, _organiser, Ct)).IsSuccess);
        Assert.Equal(0, _library.Reads);

        _selection.Ballots = [.. _selection.Ballots.Take(1), AnyGame(_ben, PreferredComplexity.Heavy)];
        Assert.True((await Request().ProposeAsync(_night, "ByHand", null, _organiser, Ct)).IsSuccess);
        Assert.True((await Request().GetDraftAsync(_night, _organiser, Ct)).IsSuccess);
        Assert.True((await Request().GetVotersAsync(_night, _organiser, Ct)).IsSuccess);
        Assert.True((await Request().GetBuildsAsync(_night, _organiser, Ct)).IsSuccess);
        Assert.True((await Request().GetAnalysesAsync(_night, _organiser, Ct)).IsSuccess);
        Assert.True((await Request().UnseatAsync(_night, _ann, _organiser, Ct)).IsSuccess);
        Assert.True((await Request().PublishAsync(_night, _organiser, Ct)).IsSuccess);
        Assert.Equal(0, _library.Reads);

        Assert.True((await Request().ProposeAsync(_night, "Borda", null, _organiser, Ct)).IsSuccess);
        Assert.Equal(1, _library.Reads);
    }

    [Fact]
    public async Task One_request_reads_the_weights_once_for_the_strategy_the_rules_and_the_games_with_no_weight()
    {
        (await _nights.GetAsync(_night, Ct))!.FillTableBuilding("Borda");
        await _rules.ChooseAsync([new("NewcomersOffHeavyGames", true)], _organiser, Ct);
        _selection.Ballots = [.. _selection.Ballots.Take(1), AnyGame(_ben, PreferredComplexity.Heavy)];
        _library.Weights[_ark] = 3.8m;
        _library.Weights[_azul] = 0m;

        var built = (await Request().BuildAsync(_night, "Borda", null, _organiser, Ct)).Value!;
        Assert.Equal([_azul], built.NoWeight);
        Assert.Equal(1, _library.Reads);

        // The analyses check the rules again for each proposal.
        Assert.NotEmpty((await Request().GetAnalysesAsync(_night, _organiser, Ct)).Value!.Drafts);
        Assert.Equal(2, _library.Reads);
    }

    [Fact]
    public async Task The_forecast_is_built_with_how_heavy_the_games_are()
    {
        // The analyses run the night's own strategy for their forecast: without the weights, every game would count as having none (#113).
        (await _nights.GetAsync(_night, Ct))!.FillTableBuilding("Weighed");
        _selection.Ballots = [AnyGame(_ben, PreferredComplexity.Heavy)];
        _library.Weights[_ark] = 3.8m;
        _library.Weights[_azul] = 1.8m;
        var weighed = new Weighed();

        Assert.True((await Request(weighed).GetAnalysesAsync(_night, _organiser, Ct)).IsSuccess);

        Assert.Equal([(_ark, 3.8m), (_azul, 1.8m)], weighed.Offers.Select(o => (o.GameId, o.Weight)));
    }

    /// <summary>Builds no tables, and keeps the offers it was given.</summary>
    private sealed class Weighed : ITableBuildingStrategy
    {
        public string Name => "Weighed";
        public OptionDescription Description { get; } = new("Weighed", "Test only.", []);
        public Type SettingsType => typeof(object);
        public IReadOnlyList<HostOfferDto> Offers { get; private set; } = [];

        public TableProposal Propose(TableBuildingInput input)
        {
            Offers = input.Offers;
            return new([]);
        }
    }

    /// <summary>Counts the rules that block Ann next to Ben at a table: shows which rule data an analysis was given.</summary>
    private sealed class RuleProbe(PersonId ann, PersonId ben, GameId game, PersonId host) : ITableAnalysis
    {
        public string Name => "RuleProbe";
        public OptionDescription Description { get; } = new("Rule probe", "Test only.", []);
        public Type SettingsType => typeof(object);
        public IReadOnlyList<TableAnalysisLine> Analyse(TableAnalysisInput input) =>
            [new("blocks", input.Night.PlacementRules.Check(ann, game, host, [ben]).Count.ToString(System.Globalization.CultureInfo.InvariantCulture))];
    }

    private sealed class Settings : IPlacementSettingsRepository
    {
        private readonly Dictionary<string, string> _all = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;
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

    private sealed class Games : IGameQueries
    {
        public Task<int> CountGamesAsync(CancellationToken ct) => throw new NotSupportedException();
        public Task<GameDto?> GetAsync(GameId id, CancellationToken ct) => Task.FromResult<GameDto?>(null);
        public int Reads { get; private set; }
        public Dictionary<GameId, decimal> Weights { get; } = [];

        public Task<IReadOnlyDictionary<GameId, GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<GameId, decimal>> GetWeightsAsync(IEnumerable<GameId> ids, CancellationToken ct)
        {
            Reads++;
            return Task.FromResult<IReadOnlyDictionary<GameId, decimal>>(Weights.Where(w => ids.Contains(w.Key)).ToDictionary());
        }

        public bool FitsTheNight(GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing) => true;
    }

    private sealed class Plans : ISeatingRepository
    {
        private readonly List<SeatingPlan> _all = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;
        public Task<SeatingPlan?> GetAsync(GameNightId night, CancellationToken ct) => Task.FromResult(_all.FirstOrDefault(p => p.GameNightId == night));
        public Task<IReadOnlyList<SeatingPlan>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<SeatingPlan>>(_all.ToList());
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Table>>> GetPublishedAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameNightId, IReadOnlyList<Table>>>(
                _all.Where(p => nights.Contains(p.GameNightId) && p.Published is not null).ToDictionary(p => p.GameNightId, p => p.Published!));
        public Task<IReadOnlySet<GameNightId>> GetNightsWithPublishedTablesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlySet<GameNightId>>(_all.Where(p => nights.Contains(p.GameNightId) && p.Published is not null).Select(p => p.GameNightId).ToHashSet());
        public void Add(SeatingPlan plan) => _all.Add(plan);
        public async Task<SeatingPlan> GetOrStartAsync(GameNightId night, CancellationToken ct)
        {
            if (await GetAsync(night, ct) is { } found)
            {
                return found;
            }

            var plan = SeatingPlan.Start(night);
            _all.Add(plan);
            return plan;
        }
        public List<TablesBuild> Builds { get; } = [];
        public Task<IReadOnlyList<TablesBuild>> GetBuildsAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<TablesBuild>>(Builds.Where(b => b.NightId == night).OrderBy(b => b.At).ToList());
        public void AddBuild(TablesBuild build) => Builds.Add(build);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeSelection : ISelectionQueries
    {
        public IReadOnlyList<OfferedGameDto> Offered { get; set; } = [];
        public IReadOnlyList<BallotDto> Ballots { get; set; } = [];
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PhaseDto>>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetPhasesAsync(n, ct));
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<OfferedGameDto>>> GetOfferedGamesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetOfferedGamesAsync(n, ct));
        public Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<BallotDto>>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => EachNight.Of(nights, n => GetBallotsAsync(n, ct));
        public Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<PhaseDto>>([]);
        public Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct) => Task.FromResult(Offered);
        public Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult(Ballots.FirstOrDefault(b => b.PersonId == person));
        public Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(Ballots);
        public SelectionClubSettings NightSettings { get; set; } = new();
        public Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(NightSettings);
        public Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult(new RememberedMarksDto([], []));
    }

    [Fact]
    public async Task Everyone_is_new_for_their_first_nights_and_an_organisers_unmark_or_mark_overrides_it()
    {
        // Each of them has registered for this one night: within the club's first 3.
        var newcomers = await _rules.GetNewcomersAsync(_night, Ct);
        Assert.Contains(_ann, newcomers);

        // A false positive (say, a returning member on a new device): the organiser unmarks them, and it sticks.
        await _membership.SetAsync(_ann, false, _organiser, Ct);
        Assert.DoesNotContain(_ann, await _rules.GetNewcomersAsync(_night, Ct));
        Assert.Contains(_ben, await _rules.GetNewcomersAsync(_night, Ct));

        await _membership.SetAsync(_ann, true, _organiser, Ct);
        Assert.Contains(_ann, await _rules.GetNewcomersAsync(_night, Ct));
        Assert.Equal(2, _membership.MarkEvents.Count);
    }

    [Fact]
    public async Task With_no_newcomer_nights_only_people_marked_new_are_new()
    {
        await _settings.SetAsync("club:newcomer-nights", "0", Ct); // Seating's own (#117)
        await _membership.SetAsync(_ben, true, _organiser, Ct);

        Assert.Equal([_ben], await _rules.GetNewcomersAsync(_night, Ct));
    }

    [Fact]
    public async Task Someone_past_their_first_nights_is_not_new()
    {
        await _settings.SetAsync("club:newcomer-nights", "1", Ct); // Seating's own (#117)
        var earlier = GameNight.Schedule(new DateOnly(2026, 11, 30), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null);
        earlier.Register(_ann, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);
        _nights.Add(earlier);

        var newcomers = await _rules.GetNewcomersAsync(_night, Ct);

        Assert.DoesNotContain(_ann, newcomers);
        Assert.Contains(_ben, newcomers);
    }
}
