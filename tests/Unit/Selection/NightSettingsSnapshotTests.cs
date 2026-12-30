using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.Domain.Phases;
using GameKnights.Selection.Domain.Settings;
using GameKnights.Selection.Domain.Votes;
using GameKnights.Selection.GameOffering.HostPicks;
using GameKnights.Selection.HostSelection.Volunteer;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.Selection.ParticipantChoice.RankedChoice;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// The night's settings snapshot (FR-040, FR-021a; T101, CA-C2): taken when the night opens, then read for the
/// ballot's rank limit and the points, so changing the club's settings later leaves the night as it opened.
/// </summary>
[Trait("Category", "Unit")]
public class NightSettingsSnapshotTests
{
    private readonly FakeMembership _membership = new();
    private readonly InMemoryGameNights _nights = new();
    private readonly Repo _repo = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly NightSettingsSnapshot _snapshots;
    private readonly SelectionOptions _options;
    private readonly GameNightId _night = GameNightId.New();
    private static readonly GameId A = GameId.New(), B = GameId.New(), C = GameId.New();

    public NightSettingsSnapshotTests()
    {
        _membership.Settings = Club(maxRanks: 3, first: 3);
        _repo.ClubDefaults = GameKnights.Selection.Domain.Settings.ClubSelectionDefaults.Start("Democracy");
        _snapshots = new NightSettingsSnapshot(_repo, _membership, new GameNightQueries(_nights, _membership, _clock), _clock);
        _options = new SelectionOptions(
            _snapshots,
            new OptionRegistry<ISelectionMode>([new Democracy()]),
            new OptionRegistry<IHostSelectionPolicy>([new Volunteer()]),
            new OptionRegistry<IGameOfferingPolicy>([new HostPicks()]),
            new OptionRegistry<IParticipantChoicePolicy>([new RankedChoice()]));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ClubSettingsDto Club(int maxRanks, decimal first) => new(
        "Club", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, null, 15,
        new BordaWeights(first, 2, 1, 0.5m), 3, maxRanks, true, SelectionMode: "Democracy");

    private Task Open() => new TakeNightSettings(_snapshots).HandleAsync(
        new GameNightOpened(_night, new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null), Ct);

    [Fact]
    public async Task The_snapshot_is_taken_when_the_night_opens_and_the_ballot_check_reads_it_after_the_club_changes()
    {
        await Open();
        _membership.Settings = Club(maxRanks: 1, first: 9);

        var chosen = await _options.ChosenAsync(_night, Ct);

        Assert.Equal(3, chosen.Club.MaxRanks);
        // The points are Seating's (#117): a new night's snapshot holds none.
        Assert.Null(chosen.Club.BordaFirst);
        var ballot = Ballot.Start(_night, PersonId.New());
        Assert.Null(ballot.Cast(chosen.ParticipantChoice, chosen.Club, [A, B, C], [], [], new HashSet<GameId> { A, B, C }, Channel.OpenLink, false, _clock.GetUtcNow()));
    }

    [Fact]
    public async Task A_club_that_raises_its_limit_after_the_night_opened_does_not_let_the_night_take_more_ranks()
    {
        await Open();
        _membership.Settings = Club(maxRanks: 5, first: 3);

        var chosen = await _options.ChosenAsync(_night, Ct);
        var refused = Ballot.Start(_night, PersonId.New())
            .Cast(chosen.ParticipantChoice, chosen.Club, [A, B, C, GameId.New()], [], [], new HashSet<GameId> { A, B, C }, Channel.OpenLink, false, _clock.GetUtcNow());

        Assert.NotNull(refused);
    }

    [Fact]
    public async Task A_night_opened_before_snapshots_takes_one_when_first_read_and_keeps_it()
    {
        var first = await _snapshots.GetAsync(_night, Ct);
        _membership.Settings = Club(maxRanks: 6, first: 7);

        var again = await _snapshots.GetAsync(_night, Ct);

        Assert.Equal(3, first.MaxRanks);
        Assert.Equal(first, again);
        Assert.Single(_repo.Settings);
    }

    [Fact]
    public async Task Opening_twice_keeps_the_first_snapshot()
    {
        await Open();
        _membership.Settings = Club(maxRanks: 4, first: 3);
        await Open();

        Assert.Equal(3, (await _snapshots.GetAsync(_night, Ct)).MaxRanks);
    }

    /// <summary>A night given its own selection mode runs it, before its snapshot is taken and after; one given none runs the club's.</summary>
    [Fact]
    public async Task A_night_given_its_own_selection_mode_keeps_that_one()
    {
        GameNight Night(int day, string? mode)
        {
            var night = GameNight.Schedule(new DateOnly(2026, 12, day), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null, selectionMode: mode);
            _nights.Add(night);
            return night;
        }

        var (own, clubs) = (Night(7, "AnotherMode"), Night(14, null));

        var taken = await _snapshots.ForNightAsync(own.Id, Ct);
        Assert.Single(_repo.Settings);
        Assert.Equal(("AnotherMode", 3), (taken.Mode, taken.MaxRanks));
        Assert.Equal("Democracy", (await _snapshots.GetAsync(clubs.Id, Ct)).Mode);
    }

    /// <summary>A night GameNights does not know has not opened: reading it shows the club's settings now and stores nothing.</summary>
    [Fact]
    public async Task A_night_not_yet_opened_previews_the_clubs_settings_and_stores_nothing()
    {
        Assert.Equal(3, (await _snapshots.ForNightAsync(_night, Ct)).MaxRanks);
        _membership.Settings = Club(maxRanks: 5, first: 3);

        Assert.Equal(5, (await _snapshots.ForNightAsync(_night, Ct)).MaxRanks);
        Assert.Empty(_repo.Settings);
    }

    private GameNight AddNight(int day, string? mode = null, bool cancelled = false)
    {
        var night = GameNight.Schedule(new DateOnly(2026, 12, day), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null, selectionMode: mode);
        if (cancelled)
        {
            night.Cancel();
        }

        _nights.Add(night);
        return night;
    }

    /// <summary>Set the club's default mode as the module does; the use case is internal to it.</summary>
    private async Task SetDefaultModeAsync(string mode)
    {
        var organiser = PersonId.New();
        _membership.Roles[organiser] = RoleDto.Organiser;
        var type = typeof(NightSettingsSnapshot).Assembly.GetType("GameKnights.Selection.Application.SetClubSelectionDefaults", throwOnError: true)!;
        var set = (ISetClubSelectionDefaults)Activator.CreateInstance(type, _repo, _membership, _snapshots)!;
        Assert.True((await set.SetAsync(mode, organiser, Ct)).IsSuccess);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reading_a_night_with_no_settings_saved_reads_its_settings_and_the_night_once(bool opened)
    {
        var night = opened ? AddNight(7).Id : _night;

        await _snapshots.ForNightAsync(night, Ct);

        Assert.Equal((1, 1), (_repo.SettingsReads, _nights.NightReads));
        Assert.Equal(opened ? 1 : 0, _repo.Settings.Count);
    }

    [Fact]
    public async Task Reading_a_night_with_its_settings_saved_does_not_read_the_night()
    {
        await Open();
        var before = _nights.NightReads;

        await _snapshots.ForNightAsync(_night, Ct);

        Assert.Equal(before, _nights.NightReads);
    }

    [Theory]
    [InlineData("Democracy")]
    [InlineData("democracy")]
    public async Task Saving_the_mode_the_club_already_runs_reads_no_nights_and_no_club_settings(string same)
    {
        AddNight(7);

        await SetDefaultModeAsync(same);

        Assert.Equal((0, 0), (_nights.OpenOrRestorableReads, _nights.NightReads));
        Assert.Equal(0, _membership.ClubSettingsReads);
        Assert.Empty(_repo.Settings);
    }

    [Fact]
    public async Task Changing_the_mode_first_fixes_every_open_and_restorable_night_reading_the_clubs_settings_once()
    {
        // The clock says 1 December: the night cancelled in the past can't be restored, so it is left alone.
        var past = GameNight.Schedule(new DateOnly(2026, 11, 20), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, null);
        past.Cancel();
        _nights.Add(past);
        var (open, own, cancelled, kept) = (AddNight(7), AddNight(14, "AnotherMode"), AddNight(21, cancelled: true), AddNight(28));
        await _repo.AddNightSettingsOnceAsync(NightSettings.Take(kept.Id, new SelectionClubSettings("KeptMode"), _clock.GetUtcNow()), Ct);

        await SetDefaultModeAsync("NewMode");

        Assert.Equal("NewMode", _repo.ClubDefaults!.Mode);
        Assert.Equal(
            [(open.Id, "Democracy"), (own.Id, "AnotherMode"), (cancelled.Id, "Democracy"), (kept.Id, "KeptMode")],
            _repo.Settings.OrderBy(s => _nights.All.Single(n => n.Id == s.GameNightId).Date).Select(s => (s.GameNightId, s.ToSettings().Mode)));
        // The club's defaults are asked for to compare the mode, for the settings still in force and for the row to change (the
        // store answers the later two from the row it holds), however many nights there are; and one read says which of the
        // nights have settings already.
        Assert.Equal((3, 0), (_repo.ClubDefaultsReads, _nights.NightReads));
        // Once here, and once by GameNights, for the club's date.
        Assert.Equal(2, _membership.ClubSettingsReads);
        Assert.Equal((1, 0), (_repo.NightsWithSettingsReads, _repo.SettingsReads));
    }

    /// <summary>#115: every settings answer names the mode the night runs; what is stored stays as it was.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("Retired")]
    public async Task A_stored_mode_that_is_not_offered_is_answered_as_the_first_registered_mode_and_stays_stored(string stored)
    {
        var night = AddNight(7).Id;
        await _repo.AddNightSettingsOnceAsync(NightSettings.Take(night, new SelectionClubSettings(stored), _clock.GetUtcNow()), Ct);
        var snapshots = WithModes();

        Assert.Equal(
            ["Democracy", "Democracy", "Democracy"],
            [(await snapshots.GetAsync(night, Ct)).Mode, (await snapshots.ForNightAsync(night, Ct)).Mode, (await snapshots.PeekAsync(night, Ct)).Mode]);
        Assert.Equal(stored, Assert.Single(_repo.Settings).Mode);
    }

    /// <summary>#115: the same for a night given a mode of its own that is not offered, before and after its settings are saved.</summary>
    [Fact]
    public async Task A_nights_own_mode_that_is_not_offered_is_answered_as_the_first_registered_mode_and_saved_as_given()
    {
        var night = AddNight(7, "Retired").Id;
        var snapshots = WithModes();

        Assert.Equal("Democracy", (await snapshots.PeekAsync(night, Ct)).Mode);
        Assert.Equal("Democracy", (await snapshots.ForNightAsync(night, Ct)).Mode);
        Assert.Equal("Retired", Assert.Single(_repo.Settings).Mode);
    }

    private NightSettingsSnapshot WithModes() =>
        new(_repo, _membership, new GameNightQueries(_nights, _membership, _clock), _clock, new OptionRegistry<ISelectionMode>([new Democracy()]));

    /// <summary>Selection's store, holding only what these tests read.</summary>
    private sealed class Repo : ISelectionRepository
    {
        public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => change();

        public List<NightSettings> Settings { get; } = [];
        public IOutbox Outbox { get; } = new ListOutbox();
        public int SettingsReads { get; private set; }
        public int ClubDefaultsReads { get; private set; }
        public Task<NightSettings?> GetNightSettingsAsync(GameNightId night, CancellationToken ct)
        {
            SettingsReads++;
            return Task.FromResult(Settings.FirstOrDefault(s => s.GameNightId == night));
        }
        public int NightsWithSettingsReads { get; private set; }
        public Task<IReadOnlySet<GameNightId>> GetNightsWithSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct)
        {
            NightsWithSettingsReads++;
            return Task.FromResult<IReadOnlySet<GameNightId>>(Settings.Select(s => s.GameNightId).Where(nights.Contains).ToHashSet());
        }
        public Task<IReadOnlySet<GameNightId>> GetNightsWithCompleteOwnPointsPerRankAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<GameKnights.Selection.Domain.Votes.RememberedMark>> GetRememberedMarksAsync(PersonId person, CancellationToken ct) => Task.FromResult<IReadOnlyList<GameKnights.Selection.Domain.Votes.RememberedMark>>([]);
        public void AddRememberedMark(GameKnights.Selection.Domain.Votes.RememberedMark mark) { }
        public void RemoveRememberedMark(GameKnights.Selection.Domain.Votes.RememberedMark mark) { }
        public GameKnights.Selection.Domain.Settings.ClubSelectionDefaults? ClubDefaults { get; set; }
        public Task<GameKnights.Selection.Domain.Settings.ClubSelectionDefaults?> GetClubDefaultsAsync(CancellationToken ct)
        {
            ClubDefaultsReads++;
            return Task.FromResult(ClubDefaults);
        }
        public void AddClubDefaults(GameKnights.Selection.Domain.Settings.ClubSelectionDefaults defaults) => ClubDefaults = defaults;

        public Task<NightSettings> AddNightSettingsOnceAsync(NightSettings settings, CancellationToken ct)
        {
            if (Settings.FirstOrDefault(s => s.GameNightId == settings.GameNightId) is { } kept)
            {
                return Task.FromResult(kept);
            }

            Settings.Add(settings);
            return Task.FromResult(settings);
        }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<IReadOnlyList<NightSettings>> GetNightSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<NightSettings>>(Settings.Where(s => nights.Contains(s.GameNightId)).ToList());
        public Task<IReadOnlyList<Phase>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => Task.FromResult<IReadOnlyList<Phase>>([]);
        public Task<IReadOnlyList<Nomination>> GetNominationsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => Task.FromResult<IReadOnlyList<Nomination>>([]);
        public Task<IReadOnlyList<Ballot>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => Task.FromResult<IReadOnlyList<Ballot>>([]);
        public Task<IReadOnlyList<Phase>> GetPhasesAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<Phase>>([]);
        public Task<IReadOnlyList<Phase>> GetUnsettledPhasesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Phase>>([]);
        public void AddPhase(Phase phase) { }
        public Task<IReadOnlyList<Nomination>> GetNominationsAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<Nomination>>([]);
        public void AddNomination(Nomination nomination) { }
        public Task<IReadOnlyList<Ballot>> GetBallotsAsync(GameNightId night, CancellationToken ct) => Task.FromResult<IReadOnlyList<Ballot>>([]);
        public Task<Ballot?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult<Ballot?>(null);
        public Task<IReadOnlyList<Ballot>> GetBallotsOfAsync(PersonId person, CancellationToken ct) => Task.FromResult<IReadOnlyList<Ballot>>([]);
        public void RemoveBallot(Ballot ballot) { }
        public Task<IReadOnlyList<Nomination>> GetNominationsOfAsync(PersonId person, CancellationToken ct) => Task.FromResult<IReadOnlyList<Nomination>>([]);
        public void AddBallot(Ballot ballot) { }
    }
}
