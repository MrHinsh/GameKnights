using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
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
/// Build tables as the organiser uses it (T130, T134, T138, T145, T146): a reload keeps hand-picked tables;
/// drafts from different strategies are kept to compare and one is adopted; the number of games and the
/// night's points are stored on the plan; tables are added, dropped and given another game by hand.
/// </summary>
public class BuildTablesUseCaseTests
{
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeSelection _selection = new();
    private readonly Plans _plans = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New();
    private readonly PersonId _rachel = PersonId.New(), _duncan = PersonId.New(), _ann = PersonId.New(), _ben = PersonId.New();
    private readonly GameId _ark = GameId.New(), _azul = GameId.New();
    private readonly Guid _arkOffer = Guid.NewGuid(), _azulOffer = Guid.NewGuid();
    private readonly ArrangeSeating _seating;
    private readonly GameNightId _night;

    public BuildTablesUseCaseTests()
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
            new OfferedGameDto(_ark, [new OfferedHostDto(_arkOffer, _rachel, false, 2, 4, [])], 2),
            new OfferedGameDto(_azul, [new OfferedHostDto(_azulOffer, _duncan, false, 2, 4, [])], 1),
        ];
        _selection.Ballots =
        [
            new BallotDto(_ann, [_ark, _azul], [], [], Channel.OpenLink, false, _clock.GetUtcNow()),
            new BallotDto(_ben, [_ark], [_azul], [], Channel.OpenLink, false, _clock.GetUtcNow()),
        ];
        var options = new SeatingOptions(
            new OptionRegistry<ITableBuildingStrategy>([new ByHand(), new Borda()]));
        _seating = new ArrangeSeating(_plans, _membership, new GameNightQueries(_nights, _membership, _clock), _selection, options, _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_late_sign_up_with_no_ballot_is_on_the_not_seated_yet_list()
    {
        // Sign-up stays open after Voting closes; the late person has no ballot (FR-001; NM-8).
        var late = PersonId.New();
        (await _nights.GetAsync(_night, Ct))!.Register(late, Channel.OpenLink, _clock.GetUtcNow(), byOrganiser: false);

        await _seating.SetGamesThatRunAsync(_night, [_azulOffer], _organiser, Ct);
        var draft = (await _seating.GetDraftAsync(_night, _organiser, Ct)).Value!;

        Assert.Contains(late, draft.Unseated);
        Assert.DoesNotContain(draft.Draft, t => t.Seats.Contains(late));
    }

    [Fact]
    public async Task A_reload_keeps_hand_picked_tables()
    {
        await _seating.SetGamesThatRunAsync(_night, [_azulOffer], _organiser, Ct);
        await _seating.SeatAsync(_night, _ann, 1, _organiser, Ct);

        var reloaded = (await _seating.GetDraftAsync(_night, _organiser, Ct)).Value!;
        var again = (await _seating.GetDraftAsync(_night, _organiser, Ct)).Value!;

        var table = Assert.Single(again.Draft);
        Assert.Equal(_azul, table.GameId);
        Assert.Equal([_duncan, _ann], table.Seats);
        Assert.Equal(reloaded.Draft.Single().Seats, table.Seats);
    }

    [Fact]
    public async Task Drafts_from_two_strategies_are_kept_to_compare_and_the_draft_changes_only_on_adopt()
    {
        await _seating.SetGamesThatRunAsync(_night, [_azulOffer], _organiser, Ct);

        await _seating.ProposeAsync(_night, "Borda", 1, _organiser, Ct);
        var both = (await _seating.ProposeAsync(_night, "ByHand", null, _organiser, Ct)).Value!;

        Assert.Equal(["Borda", "ByHand"], both.Proposals!.Select(p => p.Strategy));
        Assert.Equal(_azul, Assert.Single(both.Draft).GameId);
        var borda = both.Proposals![0];
        Assert.Equal(_ark, Assert.Single(borda.Tables).GameId);
        Assert.Contains(_duncan, borda.Unseated);
        Assert.Equal(2, _plans.Events.Events.OfType<TablesBuilt>().Count());

        var adopted = (await _seating.AdoptAsync(_night, borda.Id, _organiser, Ct)).Value!;

        Assert.Equal(_ark, Assert.Single(adopted.Draft).GameId);
        Assert.Equal(2, adopted.Proposals!.Count);
        Assert.Single(_plans.Events.Events.OfType<ProposalAdopted>());
        Assert.Equal("proposal-not-found", (await _seating.AdoptAsync(_night, Guid.NewGuid(), _organiser, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task Building_takes_the_draft_only_when_there_is_none_and_never_replaces_one()
    {
        await _seating.SetGamesThatRunAsync(_night, [_azulOffer], _organiser, Ct);

        var built = (await _seating.BuildAsync(_night, "Borda", 1, _organiser, Ct)).Value!;

        Assert.Equal(_azul, Assert.Single(built.Draft).GameId);
        var kept = Assert.Single(built.Proposals!);
        Assert.Equal(_ark, Assert.Single(kept.Tables).GameId);
        Assert.Contains(built.Warnings!, w => w.Contains("kept to compare", StringComparison.Ordinal));

        var adopted = (await _seating.AdoptAsync(_night, kept.Id, _organiser, Ct)).Value!;
        Assert.Equal(_ark, Assert.Single(adopted.Draft).GameId);
    }

    [Fact]
    public async Task The_stored_number_of_games_is_used_when_building_without_one()
    {
        var set = (await _seating.SetGamesToRunAsync(_night, 1, _organiser, Ct)).Value!;
        var built = (await _seating.BuildAsync(_night, "Borda", null, _organiser, Ct)).Value!;

        Assert.Equal(1, set.GamesToRun);
        Assert.Single(built.Draft);
        Assert.Equal(1, _plans.Events.Events.OfType<TablesBuilt>().Single().GamesToRun);
        Assert.Null((await _seating.SetGamesToRunAsync(_night, null, _organiser, Ct)).Value!.GamesToRun);
        Assert.Equal("games-to-run-invalid", (await _seating.SetGamesToRunAsync(_night, 0, _organiser, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task The_nights_points_replace_the_clubs_until_cleared()
    {
        var custom = new PointsPerRank(5, 3, 1, 0);
        Assert.Equal(custom, (await _seating.SetPointsAsync(_night, custom, _organiser, Ct)).Value!.NightPoints);

        var voters = (await _seating.GetVotersAsync(_night, _organiser, Ct)).Value!;
        Assert.Equal(custom, voters.Points);
        Assert.Equal(10m, voters.Offers.Single(o => o.GameId == _ark).Points);

        await _seating.SetPointsAsync(_night, null, _organiser, Ct);
        Assert.Equal(new PointsPerRank(3, 2, 1, 0.5m), (await _seating.GetVotersAsync(_night, _organiser, Ct)).Value!.Points);
        Assert.Equal("points-invalid", (await _seating.SetPointsAsync(_night, new PointsPerRank(-1, 0, 0, 0), _organiser, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task Points_and_ranks_come_from_the_nights_snapshot_not_the_clubs_current_settings()
    {
        // FR-021a, FR-040 (T101, CA-C2): the club's points change after the night opened; the night keeps its own.
        _selection.NightSettings = new SelectionClubSettings(MaxRanks: 5, BordaFirst: 4, BordaSecond: 2, BordaThird: 1, BordaOk: 1);
        _membership.Settings = _membership.Settings! with { Borda = new BordaWeights(9, 9, 9, 9), MaxRanks = 2 };

        var voters = (await _seating.GetVotersAsync(_night, _organiser, Ct)).Value!;

        Assert.Equal(new PointsPerRank(4, 2, 1, 1), voters.Points);
        Assert.Equal(8m, voters.Offers.Single(o => o.GameId == _ark).Points);
    }

    [Fact]
    public async Task Tables_are_added_dropped_and_given_another_game_by_hand()
    {
        var added = (await _seating.AddTableAsync(_night, _arkOffer, _organiser, Ct)).Value!;
        Assert.Equal([_rachel], Assert.Single(added.Draft).Seats);
        Assert.Equal("one-game-per-host", (await _seating.AddTableAsync(_night, _arkOffer, _organiser, Ct)).Refusal!.Code);

        await _seating.SeatAsync(_night, _ann, 1, _organiser, Ct);
        var swapped = (await _seating.SwapGameAsync(_night, 1, _azulOffer, _organiser, Ct)).Value!;
        var table = Assert.Single(swapped.Draft);
        Assert.Equal(_azul, table.GameId);
        Assert.Equal(_duncan, table.Host);
        Assert.Equal([_duncan, _rachel, _ann], table.Seats);

        var dropped = (await _seating.RemoveTableAsync(_night, 1, _organiser, Ct)).Value!;
        Assert.Empty(dropped.Draft);
        Assert.Equal("table-not-found", (await _seating.RemoveTableAsync(_night, 1, _organiser, Ct)).Refusal!.Code);
        Assert.Equal(3, _plans.Events.Events.OfType<DraftTableChanged>().Count());
    }

    [Fact]
    public async Task Every_built_method_is_listed_and_Runoff_runs_on_ballots_with_OK_marks()
    {
        // T281 (decided 2026-12-14): Ben ticked Azul OK; Runoff (STV) counts it as an equal last choice, so it is not refused.
        var seating = WithStv();

        var voters = (await seating.GetVotersAsync(_night, _organiser, Ct)).Value!;
        Assert.Equal(["ByHand", "Borda", "Stv"], voters.Strategies.Select(s => s.Name));
        Assert.Equal(["By hand", "Points (Borda)", "Runoff (STV)"], voters.Strategies.Select(s => s.PlainName));
        Assert.Equal("ByHand", voters.DefaultStrategy);
        Assert.All(voters.Strategies, s => Assert.Null(s.Disallowed));

        var proposed = await seating.ProposeAsync(_night, "Stv", null, _organiser, Ct);
        Assert.True(proposed.IsSuccess, proposed.Refusal?.Message);
        Assert.True((await seating.BuildAsync(_night, "Stv", null, _organiser, Ct)).IsSuccess);
    }

    [Fact]
    public async Task A_preview_changes_neither_the_draft_nor_the_published_tables()
    {
        await _seating.SetGamesThatRunAsync(_night, [_azulOffer], _organiser, Ct);
        await _seating.SeatAsync(_night, _ann, 1, _organiser, Ct);
        await _seating.PublishAsync(_night, _organiser, Ct);
        var before = (await _seating.GetDraftAsync(_night, _organiser, Ct)).Value!;

        var previewed = (await _seating.ProposeAsync(_night, "Borda", null, _organiser, Ct)).Value!;

        Assert.Equal(before.Draft.Single().Seats, previewed.Draft.Single().Seats);
        Assert.Equal(before.Published!.Single().Seats, previewed.Published!.Single().Seats);
        Assert.False(previewed.HasUnpublishedChanges);
        Assert.Null(previewed.AdoptedProposal);
    }

    [Fact]
    public async Task Using_a_method_the_night_does_not_offer_is_noted_in_the_club_log_and_moves_after_count_as_changes_by_hand()
    {
        var proposed = (await _seating.ProposeAsync(_night, "Borda", 1, _organiser, Ct)).Value!;
        var used = (await _seating.AdoptAsync(_night, proposed.Proposals!.Single().Id, _organiser, Ct)).Value!;

        var adopted = Assert.Single(_plans.Events.Events.OfType<ProposalAdopted>());
        Assert.False(adopted.TonightsMethod);
        Assert.Contains("not tonight's method", adopted.After, StringComparison.Ordinal);
        Assert.Equal("Borda", used.AdoptedStrategy);
        Assert.Equal(0, used.HandChanges);

        var someone = used.Draft.Single().Seats.Last(p => p != used.Draft.Single().Host);
        var moved = (await _seating.UnseatAsync(_night, someone, _organiser, Ct)).Value!;
        Assert.Equal(1, moved.HandChanges);
        Assert.Equal("Borda", moved.AdoptedStrategy);
    }

    [Fact]
    public async Task Clear_unseats_everyone_and_the_board_is_by_hand_again()
    {
        var built = (await _seating.BuildAsync(_night, "Borda", 1, _organiser, Ct)).Value!;
        Assert.Equal("Borda", built.AdoptedStrategy);

        var cleared = (await _seating.SetGamesThatRunAsync(_night, [], _organiser, Ct)).Value!;

        Assert.Empty(cleared.Draft);
        Assert.Equal(4, cleared.Unseated.Count);
        Assert.Null(cleared.AdoptedStrategy);
        Assert.Equal(0, cleared.HandChanges);
    }

    private ArrangeSeating WithStv() => new(_plans, _membership, new GameNightQueries(_nights, _membership, _clock), _selection,
        new SeatingOptions(new OptionRegistry<ITableBuildingStrategy>([new ByHand(), new Borda(), new GameKnights.Seating.TableBuilding.Stv.Stv()])), _clock);

    [Fact]
    public void Only_the_last_proposals_are_kept()
    {
        var plan = SeatingPlan.Start(_night);
        for (var i = 0; i < SeatingPlan.ProposalsKept + 2; i++)
        {
            plan.Keep("ByHand", null, i, _clock.GetUtcNow(), new TableProposal([]));
        }

        Assert.Equal(SeatingPlan.ProposalsKept, plan.Proposals.Count);
        Assert.Equal(2, plan.Proposals[0].Seed);
    }

    // History (T280, M138): a TablesBuild per build, use or clear; restore writes a new entry.

    [Fact]
    public async Task A_first_build_a_use_and_a_clear_each_write_a_History_entry_and_a_preview_writes_none()
    {
        await _seating.BuildAsync(_night, "Borda", 1, _organiser, Ct);
        var preview = (await _seating.ProposeAsync(_night, "ByHand", null, _organiser, Ct)).Value!;
        Assert.Single(_plans.Builds);

        _clock.Advance(TimeSpan.FromMinutes(1));
        await _seating.AdoptAsync(_night, preview.Proposals![^1].Id, _organiser, Ct);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _seating.SetGamesThatRunAsync(_night, [], _organiser, Ct);

        var history = (await _seating.GetBuildsAsync(_night, _organiser, Ct)).Value!;
        Assert.Equal(["ByHand", "ByHand", "Borda"], history.Select(b => b.Method));
        Assert.Empty(history[0].Draft);
        var borda = history[2];
        Assert.Equal(_ark, Assert.Single(borda.Draft).GameId);
        Assert.Equal(borda.Draft.Sum(t => t.Seats.Count), borda.SeatedCount);
        Assert.Equal(_organiser, borda.By);
        Assert.Null(borda.RestoredFrom);
    }

    [Fact]
    public async Task Restoring_a_build_makes_it_the_draft_and_writes_a_new_entry_that_names_it()
    {
        await _seating.BuildAsync(_night, "Borda", 1, _organiser, Ct);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _seating.SetGamesThatRunAsync(_night, [], _organiser, Ct);
        var borda = (await _seating.GetBuildsAsync(_night, _organiser, Ct)).Value!.Single(b => b.Method == "Borda");

        _clock.Advance(TimeSpan.FromMinutes(1));
        var restored = (await _seating.RestoreBuildAsync(_night, borda.Id, _organiser, Ct)).Value!;

        Assert.Equal(borda.Draft.Single().Seats, Assert.Single(restored.Draft).Seats);
        Assert.Null(restored.AdoptedStrategy);
        var history = (await _seating.GetBuildsAsync(_night, _organiser, Ct)).Value!;
        Assert.Equal(3, history.Count);
        Assert.Equal(TablesBuild.RestoreMethod, history[0].Method);
        Assert.Equal(borda.Id, history[0].RestoredFrom);
        Assert.Equal(borda.Id, Assert.Single(_plans.Events.Events.OfType<TablesBuildRestored>()).RestoredFrom);
    }

    [Fact]
    public async Task Restoring_after_publishing_leaves_the_published_tables_and_marks_changes_to_publish()
    {
        await _seating.BuildAsync(_night, "Borda", 1, _organiser, Ct);
        var first = (await _seating.GetBuildsAsync(_night, _organiser, Ct)).Value!.Single();
        await _seating.SeatAsync(_night, _duncan, 1, _organiser, Ct);
        await _seating.PublishAsync(_night, _organiser, Ct);

        var restored = (await _seating.RestoreBuildAsync(_night, first.Id, _organiser, Ct)).Value!;

        Assert.True(restored.HasUnpublishedChanges);
        Assert.Contains(_duncan, restored.Published!.Single().Seats);
        Assert.DoesNotContain(_duncan, restored.Draft.Single().Seats);
    }

    [Fact]
    public async Task Restoring_a_build_that_is_not_in_the_History_or_without_being_an_organiser_is_refused()
    {
        Assert.Equal("build-not-found", (await _seating.RestoreBuildAsync(_night, Guid.NewGuid(), _organiser, Ct)).Refusal!.Code);
        Assert.Equal("organisers-only", (await _seating.GetBuildsAsync(_night, _ann, Ct)).Refusal!.Code);
        Assert.Equal("organisers-only", (await _seating.RestoreBuildAsync(_night, Guid.NewGuid(), _ann, Ct)).Refusal!.Code);
    }

    [Fact]
    public void A_build_records_the_draft_seats_and_problems_and_only_a_restore_names_its_source()
    {
        var plan = SeatingPlan.Start(_night);
        plan.Adopt([new TableDto(1, _ark, _rachel, 2, 4, [_rachel, _ann])]);

        var build = TablesBuild.Record(plan, "Borda", _organiser, _clock.GetUtcNow(), 2);

        Assert.Equal(2, build.SeatedCount);
        Assert.Equal(2, build.ProblemCount);
        Assert.Equal(_night, build.NightId);
        Assert.Equal([_rachel, _ann], Assert.Single(build.Draft).Seats);
        Assert.Throws<ArgumentException>(() => TablesBuild.Record(plan, "Borda", _organiser, _clock.GetUtcNow(), 0, Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => TablesBuild.Record(plan, TablesBuild.RestoreMethod, _organiser, _clock.GetUtcNow(), 0));
    }

    [Fact]
    public void A_plan_restores_only_its_own_nights_builds_and_keeps_what_was_published()
    {
        var plan = SeatingPlan.Start(_night);
        plan.Adopt([new TableDto(1, _ark, _rachel, 2, 4, [_rachel, _ann])]);
        var build = TablesBuild.Record(plan, "Borda", _organiser, _clock.GetUtcNow(), 0);
        plan.Seat(_ben, 1);
        plan.Publish([_rachel, _ann, _ben], _clock.GetUtcNow());

        Assert.Null(plan.RestoreBuild(build));

        Assert.Equal([_rachel, _ann], plan.Draft.Single().Seats);
        Assert.Contains(_ben, plan.Published!.Single().Seats);
        Assert.True(plan.HasUnpublishedChanges);
        var other = SeatingPlan.Start(GameNightId.New());
        Assert.Equal("build-not-found", other.RestoreBuild(build)!.Code);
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
}
