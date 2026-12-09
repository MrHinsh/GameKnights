using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Allocators.Manual;
using GameKnights.Seating.Application;
using GameKnights.Seating.Approaches.AllocatorWithReview;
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
            "Club", "The Hall", DayOfWeek.Monday, new TimeOnly(19, 0), new TimeOnly(23, 0), "Europe/London", 4, 0, 15,
            ScoringMethodDto.Borda, new BordaWeights(3, 2, 1, 0.5m), 3, 3, true);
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
        var registry = new OptionRegistry<IPlacementRule>([new KeepApart(), new NewcomersOffHeavyGames()]);
        var queries = new GameNightQueries(_nights, _membership, _clock);
        _rules = new ManagePlacementRules(_settings, _membership, queries, _selection, new Games(), registry, _clock);
        var options = new SeatingOptions(
            _membership,
            new OptionRegistry<ISeatingApproach>([new AllocatorWithReview()]),
            new OptionRegistry<IAllocator>([new ManualAllocator()]),
            new OptionRegistry<ITableBuildingStrategy>([new ByHand(), new Borda()]));
        _seating = new ArrangeSeating(_plans, _membership, queries, _selection, options, _clock, _rules);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_organisers_change_rules_and_the_order_and_choices_are_kept_and_audited()
    {
        Assert.Equal("organisers-only", (await _rules.ChooseAsync([new("KeepApart", true)], _ann, Ct)).Refusal!.Code);

        var list = (await _rules.ChooseAsync([new("NewcomersOffHeavyGames", true), new("KeepApart", false)], _organiser, Ct)).Value!;

        Assert.Equal(["NewcomersOffHeavyGames", "KeepApart", "Fairness"], list.Select(r => r.Name));
        Assert.True(list[0].On);
        Assert.False(list[2].Built);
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
    public async Task Newcomer_marks_are_organisers_only_and_audited()
    {
        Assert.Equal("organisers-only", (await _rules.SetNewcomerAsync(_ann, true, _ben, Ct)).Refusal!.Code);

        Assert.Equal([_ann], (await _rules.SetNewcomerAsync(_ann, true, _organiser, Ct)).Value!);
        Assert.Empty((await _rules.SetNewcomerAsync(_ann, false, _organiser, Ct)).Value!);
        Assert.Equal(2, _settings.Events.Events.OfType<NewcomerMarkChanged>().Count());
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
        public Task<GameDto?> GetAsync(GameId id, CancellationToken ct) => Task.FromResult<GameDto?>(null);
        public Task<IReadOnlyDictionary<GameId, GameDto>> GetManyAsync(IEnumerable<GameId> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<GameId, GameDto>>(new Dictionary<GameId, GameDto>());
        public bool FitsTheNight(GameDto game, int teachAllowanceMinutes, bool willingToTeach, TimeOnly start, TimeOnly closing) => true;
    }

    private sealed class Plans : ISeatingRepository
    {
        private readonly List<SeatingPlan> _all = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;
        public Task<SeatingPlan?> GetAsync(GameNightId night, CancellationToken ct) => Task.FromResult(_all.FirstOrDefault(p => p.GameNightId == night));
        public Task<IReadOnlyList<SeatingPlan>> GetAllAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<SeatingPlan>>(_all.ToList());
        public void Add(SeatingPlan plan) => _all.Add(plan);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeSelection : ISelectionQueries
    {
        public IReadOnlyList<OfferedGameDto> Offered { get; set; } = [];
        public IReadOnlyList<BallotDto> Ballots { get; set; } = [];
        public Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<PhaseDto>>([]);
        public Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct) => Task.FromResult(Offered);
        public Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult(Ballots.FirstOrDefault(b => b.PersonId == person));
        public Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(Ballots);
    }

    [Fact]
    public async Task Everyone_is_new_for_their_first_nights_and_an_organisers_unmark_or_mark_overrides_it()
    {
        // Each of them has registered for this one night: within the club's first 3.
        var newcomers = await _rules.GetNewcomersAsync(_night, Ct);
        Assert.Contains(_ann, newcomers);

        // A false positive (say, a returning member on a new device): the organiser unmarks them, and it sticks.
        await _rules.SetNewcomerAsync(_ann, false, _organiser, Ct);
        Assert.DoesNotContain(_ann, await _rules.GetNewcomersAsync(_night, Ct));
        Assert.Contains(_ben, await _rules.GetNewcomersAsync(_night, Ct));

        await _rules.SetNewcomerAsync(_ann, true, _organiser, Ct);
        Assert.Contains(_ann, await _rules.GetNewcomersAsync(_night, Ct));
        Assert.Equal(2, _settings.Events.Events.OfType<NewcomerMarkChanged>().Count());
    }

    [Fact]
    public async Task With_no_newcomer_nights_only_people_marked_new_are_new()
    {
        _membership.Settings = _membership.Settings! with { NewcomerNights = 0 };
        await _rules.SetNewcomerAsync(_ben, true, _organiser, Ct);

        Assert.Equal([_ben], await _rules.GetNewcomersAsync(_night, Ct));
    }

    [Fact]
    public async Task Organisers_are_never_new_automatically_but_can_be_marked_new_by_hand()
    {
        _membership.Roles[_ann] = RoleDto.Organiser;

        Assert.DoesNotContain(_ann, await _rules.GetNewcomersAsync(_night, Ct));
        Assert.Contains(_ben, await _rules.GetNewcomersAsync(_night, Ct));

        await _rules.SetNewcomerAsync(_ann, true, _organiser, Ct);
        Assert.Contains(_ann, await _rules.GetNewcomersAsync(_night, Ct));
    }

    [Fact]
    public async Task Someone_past_their_first_nights_is_not_new()
    {
        _membership.Settings = _membership.Settings! with { NewcomerNights = 1 };
        var earlier = GameNight.Schedule(new DateOnly(2026, 11, 30), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 0, null);
        earlier.Register(_ann, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);
        _nights.Add(earlier);

        var newcomers = await _rules.GetNewcomersAsync(_night, Ct);

        Assert.DoesNotContain(_ann, newcomers);
        Assert.Contains(_ben, newcomers);
    }
}