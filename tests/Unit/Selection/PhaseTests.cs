using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.Domain.Phases;
using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// T148, T069, T071, T072, FR-009 and FR-010: a phase closes when the organiser closes it (the default) or
/// at a scheduled time; nothing is timed in code; the minute worker closes only scheduled phases; closing
/// a phase opens the next; close, extend, reopen and open are organiser-only and audited.
/// </summary>
public class PhaseTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PhaseRepository _repo = new();
    private readonly FakeMembership _membership = new();
    private readonly PersonId _organiser = PersonId.New();
    private readonly GameNightId _night = GameNightId.New();
    private readonly ControlPhases _control;
    private readonly AdvanceDuePhases _advance;

    public PhaseTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _control = new ControlPhases(_repo, new SelectionContext(_repo, _membership, _clock, DemocracyPhases.List(_repo, _membership, _clock)));
        _advance = new AdvanceDuePhases(_repo, _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset Now => _clock.GetUtcNow();

    private Task Open(params PhaseTimesDto[] times) =>
        new SetUpPhases(_repo, DemocracyPhases.List(_repo, _membership, _clock)).HandleAsync(
            new GameNightOpened(_night, new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, null, times) { OccurredAt = Now }, Ct);

    private Phase HostCall => _repo.Phases.Single(p => p.Kind == "HostCall");
    private Phase Voting => _repo.Phases.Single(p => p.Kind == "Voting");

    [Fact]
    public async Task By_default_the_host_call_opens_now_and_stays_open_however_far_the_clock_moves()
    {
        await Open();

        _clock.Advance(TimeSpan.FromDays(365));
        await _advance.AdvanceAsync(Ct);
        await _advance.AdvanceAsync(Ct);

        Assert.Equal(PhaseState.Open, HostCall.StateAt(Now));
        Assert.Null(HostCall.ClosesAt);
        Assert.Equal(PhaseState.Pending, Voting.StateAt(Now));
        Assert.DoesNotContain(_repo.Events.Events, e => e is PhaseClosed or PhaseClosingSoon);
    }

    [Fact]
    public async Task Closing_the_host_call_opens_voting_which_stays_open_until_closed()
    {
        await Open();

        var closed = await _control.CloseAsync(_night, "HostCall", _organiser, Ct);

        Assert.Equal(PhaseStateDto.Closed, closed.Value!.State);
        Assert.Equal(PhaseState.Open, Voting.StateAt(Now));
        _clock.Advance(TimeSpan.FromDays(30));
        Assert.Equal(PhaseState.Open, Voting.StateAt(Now));
        await _control.CloseAsync(_night, "Voting", _organiser, Ct);
        Assert.Equal(PhaseState.Closed, Voting.StateAt(Now));
        Assert.Equal(2, _repo.Events.Events.OfType<PhaseChanged>().Count());
    }

    [Fact]
    public async Task A_scheduled_close_closes_within_a_minute_and_announces_once()
    {
        var hostCloses = Now.AddHours(2);
        await Open(new PhaseTimesDto("HostCall", null, hostCloses));

        _clock.Advance(TimeSpan.FromHours(1));
        await _advance.AdvanceAsync(Ct);
        _clock.Advance(TimeSpan.FromHours(1).Add(TimeSpan.FromMinutes(1)));
        await _advance.AdvanceAsync(Ct);
        await _advance.AdvanceAsync(Ct);

        Assert.Equal(PhaseState.Closed, HostCall.StateAt(Now));
        Assert.Single(_repo.Events.Events.OfType<PhaseClosed>());
        // Voting followed the scheduled close, and has no close of its own.
        Assert.Equal(hostCloses, Voting.OpensAt);
        Assert.Equal(PhaseState.Open, Voting.StateAt(Now));
        // No reminders were set, so none is sent: nothing is timed in code (FR-056, NM-25).
        Assert.Empty(_repo.Events.Events.OfType<PhaseClosingSoon>());
    }

    [Fact]
    public async Task Three_reminders_each_go_once_on_their_own_timer()
    {
        var closes = Now.AddHours(30);
        await Open(new PhaseTimesDto("HostCall", null, closes, [24 * 60, 180, 30]));

        foreach (var (at, expected) in new[] { (Now.AddHours(1), 0), (closes.AddHours(-24), 1), (closes.AddHours(-23), 1),
                     (closes.AddHours(-3), 2), (closes.AddMinutes(-31), 2), (closes.AddMinutes(-30), 3), (closes.AddMinutes(-1), 3) })
        {
            _clock.SetUtcNow(at);
            await _advance.AdvanceAsync(Ct);
            await _advance.AdvanceAsync(Ct);
            Assert.Equal(expected, _repo.Events.Events.OfType<PhaseClosingSoon>().Count());
        }

        Assert.All(_repo.Events.Events.OfType<PhaseClosingSoon>(), e => Assert.Equal(closes, e.ClosesAt));
    }

    [Fact]
    public async Task Reminders_that_fall_due_together_go_as_one()
    {
        var closes = Now.AddHours(10);
        await Open(new PhaseTimesDto("HostCall", null, closes, [180, 60]));

        _clock.SetUtcNow(closes.AddMinutes(-30));
        await _advance.AdvanceAsync(Ct);

        Assert.Single(_repo.Events.Events.OfType<PhaseClosingSoon>());
    }

    [Fact]
    public async Task No_reminder_for_a_phase_closed_by_hand()
    {
        await Open(new PhaseTimesDto("Voting", null, null, [180]));
        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);

        _clock.Advance(TimeSpan.FromDays(10));
        await _advance.AdvanceAsync(Ct);

        Assert.Empty(_repo.Events.Events.OfType<PhaseClosingSoon>());
    }

    [Fact]
    public async Task Closing_early_by_hand_cancels_the_reminders_still_to_come()
    {
        var closes = Now.AddHours(10);
        await Open(new PhaseTimesDto("HostCall", null, closes, [180]));

        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);
        _clock.SetUtcNow(closes.AddMinutes(-60));
        await _advance.AdvanceAsync(Ct);

        Assert.Empty(_repo.Events.Events.OfType<PhaseClosingSoon>());
    }

    [Fact]
    public async Task Extending_a_close_sends_its_reminders_again_for_the_new_time()
    {
        var closes = Now.AddHours(2);
        await Open(new PhaseTimesDto("HostCall", null, closes, [180]));
        await _advance.AdvanceAsync(Ct);
        Assert.Single(_repo.Events.Events.OfType<PhaseClosingSoon>());

        var later = Now.AddDays(1);
        await _control.ExtendAsync(_night, "HostCall", later, _organiser, Ct);
        await _advance.AdvanceAsync(Ct);
        Assert.Single(_repo.Events.Events.OfType<PhaseClosingSoon>());

        _clock.SetUtcNow(later.AddHours(-2));
        await _advance.AdvanceAsync(Ct);
        Assert.Equal(2, _repo.Events.Events.OfType<PhaseClosingSoon>().Count());
    }

    [Fact]
    public async Task Closes_soon_is_only_for_a_scheduled_close()
    {
        await Open();
        await _advance.AdvanceAsync(Ct);

        Assert.Empty(_repo.Events.Events.OfType<PhaseClosingSoon>());
    }

    [Fact]
    public async Task Extending_a_scheduled_host_call_moves_when_voting_opens()
    {
        await Open(new PhaseTimesDto("HostCall", null, Now.AddHours(2)));

        await _control.ExtendAsync(_night, "HostCall", Now.AddDays(1), _organiser, Ct);

        Assert.Equal(Now.AddDays(1), Voting.OpensAt);
        await _control.ExtendAsync(_night, "HostCall", null, _organiser, Ct);
        Assert.Null(HostCall.ClosesAt);
        Assert.Null(Voting.OpensAt);
    }

    [Fact]
    public async Task A_closed_phase_reopens_until_a_time_or_by_hand()
    {
        await Open();
        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);

        await _control.ReopenAsync(_night, "HostCall", null, _organiser, Ct);
        Assert.Equal(PhaseState.Open, HostCall.StateAt(Now));
        Assert.Null(HostCall.ClosesAt);

        Assert.Equal("reopen-in-past", (await _control.ReopenAsync(_night, "HostCall", Now.AddMinutes(-1), _organiser, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task A_reopened_phase_is_not_announced_again()
    {
        await Open();
        await _advance.AdvanceAsync(Ct);
        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);
        await _advance.AdvanceAsync(Ct);

        await _control.ReopenAsync(_night, "HostCall", null, _organiser, Ct);
        await _advance.AdvanceAsync(Ct);
        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);
        await _advance.AdvanceAsync(Ct);

        Assert.Single(_repo.Events.Events.OfType<PhaseOpened>(), e => e.Kind == "HostCall");
        Assert.Single(_repo.Events.Events.OfType<PhaseClosed>(), e => e.Kind == "HostCall");
    }

    [Fact]
    public async Task Voting_can_be_opened_early_by_hand()
    {
        await Open();

        var opened = await _control.OpenAsync(_night, "Voting", _organiser, Ct);

        Assert.Equal(PhaseStateDto.Open, opened.Value!.State);
        Assert.Equal("phase-not-pending", (await _control.OpenAsync(_night, "Voting", _organiser, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task Only_organisers_change_phases_and_never_after_tables_are_published()
    {
        await Open();
        var member = PersonId.New();
        _membership.Roles[member] = RoleDto.Member;

        Assert.Equal("organisers-only", (await _control.CloseAsync(_night, "HostCall", member, Ct)).Refusal!.Code);

        HostCall.Lock();
        Assert.Equal("tables-published", (await _control.CloseAsync(_night, "HostCall", _organiser, Ct)).Refusal!.Code);
    }

    /// <summary>How often GameNights was told that a phase opened (#113, FR-008): it then gives the free places to the people waiting.</summary>
    private int SaidOpened => _repo.Events.Events.OfType<PhaseOpenedOrReopened>().Count(e => e.GameNightId == _night);

    /// <summary>FR-008: opened, reopened, given more time after it closed, or opened by the one before it closing: said once for each change.</summary>
    [Theory]
    [InlineData("HostCall", "reopen")]
    [InlineData("HostCall", "extend")]
    [InlineData("Voting", "reopen")]
    [InlineData("Voting", "extend")]
    public async Task A_closed_phase_that_opens_again_is_said_once(string kind, string how)
    {
        await Open();
        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);
        await _control.CloseAsync(_night, "Voting", _organiser, Ct);
        var before = SaidOpened;

        var changed = how == "reopen"
            ? await _control.ReopenAsync(_night, kind, null, _organiser, Ct)
            : await _control.ExtendAsync(_night, kind, Now.AddDays(1), _organiser, Ct);

        Assert.Equal(PhaseStateDto.Open, changed.Value!.State);
        Assert.Equal(before + 1, SaidOpened);
    }

    [Fact]
    public async Task A_phase_opened_by_hand_or_by_the_one_before_it_closing_is_said_once_and_a_change_that_opens_none_is_not()
    {
        await Open(new PhaseTimesDto("HostCall", Now.AddDays(1), null));
        Assert.Equal(0, SaidOpened);

        await _control.OpenAsync(_night, "HostCall", _organiser, Ct);
        Assert.Equal(1, SaidOpened);
        // Open already: more time opens nothing.
        await _control.ExtendAsync(_night, "HostCall", Now.AddDays(2), _organiser, Ct);
        Assert.Equal(1, SaidOpened);
        // Closing the host call opens voting: one change, said once.
        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);
        Assert.Equal(2, SaidOpened);
        // Nothing opens after voting, and a refused change changes nothing.
        await _control.CloseAsync(_night, "Voting", _organiser, Ct);
        Assert.False((await _control.CloseAsync(_night, "Voting", _organiser, Ct)).IsSuccess);
        Assert.Equal(2, SaidOpened);
    }

    [Fact]
    public async Task A_phase_that_opens_on_its_schedule_is_said_once_and_two_that_fall_due_together_once()
    {
        await Open(new PhaseTimesDto("HostCall", Now.AddHours(1), Now.AddHours(2)));
        await _advance.AdvanceAsync(Ct);
        Assert.Equal(0, SaidOpened);

        // The worker was away while the host call opened and closed and voting opened.
        _clock.Advance(TimeSpan.FromHours(3));
        await _advance.AdvanceAsync(Ct);
        await _advance.AdvanceAsync(Ct);

        Assert.Equal(2, _repo.Events.Events.OfType<PhaseOpened>().Count());
        Assert.Equal(1, SaidOpened);
    }

    /// <summary>The worker a minute later has nothing left to say about a phase a person opened: neither the places nor the "open" message twice.</summary>
    [Fact]
    public async Task A_phase_opened_by_hand_is_said_once_the_worker_included()
    {
        await Open(new PhaseTimesDto("HostCall", Now.AddDays(1), null));
        await _advance.AdvanceAsync(Ct);

        await _control.OpenAsync(_night, "HostCall", _organiser, Ct);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _advance.AdvanceAsync(Ct);
        Assert.Equal(1, SaidOpened);
        Assert.Single(_repo.Events.Events.OfType<PhaseOpened>());

        // Closing it opens voting.
        await _control.CloseAsync(_night, "HostCall", _organiser, Ct);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _advance.AdvanceAsync(Ct);
        Assert.Equal(2, SaidOpened);
        Assert.Equal(["HostCall", "Voting"], _repo.Events.Events.OfType<PhaseOpened>().Select(e => e.Kind));
        Assert.Single(_repo.Events.Events.OfType<PhaseClosed>());
    }

    [Fact]
    public async Task The_host_call_opening_on_its_schedule_is_said()
    {
        await Open(new PhaseTimesDto("HostCall", Now.AddHours(1), null));
        _clock.Advance(TimeSpan.FromMinutes(61));
        await _advance.AdvanceAsync(Ct);
        await _advance.AdvanceAsync(Ct);

        Assert.Equal(1, SaidOpened);
    }

    /// <summary>Just the phases and the outbox; the rest of Selection is not used here.</summary>
    internal sealed class PhaseRepository : ISelectionRepository
    {
        public Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct) => change();

        public List<Phase> Phases { get; } = [];
        public ListOutbox Events { get; } = new();
        public IOutbox Outbox => Events;

        public Task<IReadOnlyList<Phase>> GetPhasesAsync(GameNightId night, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Phase>>(Phases.Where(p => p.GameNightId == night).ToList());
        public Task<IReadOnlyList<Phase>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Phase>>(Phases.Where(p => nights.Contains(p.GameNightId)).ToList());
        public Task<IReadOnlyList<Nomination>> GetNominationsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Ballot>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<GameKnights.Selection.Domain.Settings.NightSettings>> GetNightSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<GameKnights.Selection.Domain.Settings.NightSettings>>(Settings.Where(s => nights.Contains(s.GameNightId)).ToList());
        public Task<IReadOnlyList<Phase>> GetUnsettledPhasesAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Phase>>(Phases.ToList());
        public void AddPhase(Phase phase) => Phases.Add(phase);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;

        public Task<IReadOnlyList<Nomination>> GetNominationsAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
        public void AddNomination(Nomination nomination) => throw new NotSupportedException();
        public Task<IReadOnlyList<Ballot>> GetBallotsAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
        public Task<Ballot?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<Ballot>> GetBallotsOfAsync(PersonId person, CancellationToken ct) => throw new NotSupportedException();
        public void RemoveBallot(Ballot ballot) => throw new NotSupportedException();
        public Task<IReadOnlyList<Nomination>> GetNominationsOfAsync(PersonId person, CancellationToken ct) => throw new NotSupportedException();
        public void AddBallot(Ballot ballot) => throw new NotSupportedException();
        public Task<IReadOnlyList<GameKnights.Selection.Domain.Votes.RememberedMark>> GetRememberedMarksAsync(PersonId person, CancellationToken ct) => Task.FromResult<IReadOnlyList<GameKnights.Selection.Domain.Votes.RememberedMark>>([]);
        public void AddRememberedMark(GameKnights.Selection.Domain.Votes.RememberedMark mark) { }
        public void RemoveRememberedMark(GameKnights.Selection.Domain.Votes.RememberedMark mark) { }

        public List<GameKnights.Selection.Domain.Settings.NightSettings> Settings { get; } = [];

        public Task<GameKnights.Selection.Domain.Settings.NightSettings?> GetNightSettingsAsync(GameNightId night, CancellationToken ct) =>
            Task.FromResult(Settings.FirstOrDefault(s => s.GameNightId == night));

        public Task<IReadOnlySet<GameNightId>> GetNightsWithSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
            Task.FromResult<IReadOnlySet<GameNightId>>(Settings.Select(s => s.GameNightId).Where(nights.Contains).ToHashSet());
        public Task<IReadOnlySet<GameNightId>> GetNightsWithCompleteOwnPointsPerRankAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => throw new NotSupportedException();

        public GameKnights.Selection.Domain.Settings.ClubSelectionDefaults? ClubDefaults { get; set; }
        public Task<GameKnights.Selection.Domain.Settings.ClubSelectionDefaults?> GetClubDefaultsAsync(CancellationToken ct) => Task.FromResult(ClubDefaults);
        public void AddClubDefaults(GameKnights.Selection.Domain.Settings.ClubSelectionDefaults defaults) => ClubDefaults = defaults;

        public Task<GameKnights.Selection.Domain.Settings.NightSettings> AddNightSettingsOnceAsync(GameKnights.Selection.Domain.Settings.NightSettings settings, CancellationToken ct)
        {
            if (Settings.FirstOrDefault(s => s.GameNightId == settings.GameNightId) is { } kept)
            {
                return Task.FromResult(kept);
            }

            Settings.Add(settings);
            return Task.FromResult(settings);
        }
    }
}
