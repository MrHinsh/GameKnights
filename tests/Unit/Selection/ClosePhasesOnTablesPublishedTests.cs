using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Phases;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>
/// FR-010, FR-024, FR-055c: publishing tables closes whatever phase of the night is still open, quietly (the tables
/// published message is the one people get), locks the phases, and publishing again changes nothing.
/// </summary>
public class ClosePhasesOnTablesPublishedTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PhaseTests.PhaseRepository _repo = new();
    private readonly FakeMembership _membership = new();
    private readonly PersonId _organiser = PersonId.New();
    private readonly GameNightId _night = GameNightId.New();
    private readonly ClosePhasesWhenTablesPublished _handler;
    private readonly AdvanceDuePhases _advance;

    public ClosePhasesOnTablesPublishedTests()
    {
        _membership.Roles[_organiser] = RoleDto.Organiser;
        _handler = new ClosePhasesWhenTablesPublished(new LockPhases(_repo, Phases, _clock));
        _advance = new AdvanceDuePhases(_repo, Phases, _clock);
    }

    private NightPhaseList Phases => DemocracyPhases.List(_repo, _membership, _clock);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset Now => _clock.GetUtcNow();

    private Phase HostCall => _repo.Phases.Single(p => p.Kind == "HostCall");
    private Phase Voting => _repo.Phases.Single(p => p.Kind == "Voting");

    private async Task OpenWithVotingOpen()
    {
        await new SetUpPhases(_repo, Phases).HandleAsync(
            new GameNightOpened(_night, new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, null, []) { OccurredAt = Now }, Ct);
        await new ControlPhases(_repo, new SelectionContext(_repo, _membership, _clock, Phases)).CloseAsync(_night, "HostCall", _organiser, Ct);
        await _advance.AdvanceAsync(Ct);
        _repo.Events.Events.Clear();
    }

    private Task Publish(bool first = true) =>
        _handler.HandleAsync(new TablesPublished(_night, first, [], _organiser) { OccurredAt = Now }, Ct);

    [Fact]
    public async Task Publishing_closes_open_voting_and_locks_the_phases()
    {
        await OpenWithVotingOpen();
        _clock.Advance(TimeSpan.FromMinutes(5));

        await Publish();

        Assert.Equal(PhaseState.Closed, Voting.StateAt(Now));
        Assert.True(Voting.Locked);
        Assert.True(HostCall.Locked);
        Assert.Single(_repo.Events.Events.OfType<PhaseChanged>(), e => e.Kind == "Voting" && e.Change == "Closed" && e.Actor == _organiser);
    }

    [Fact]
    public async Task Closes_even_when_seating_has_already_locked_the_phases()
    {
        await OpenWithVotingOpen();
        await new LockPhases(_repo, Phases).LockAsync(_night, Ct);

        await Publish();

        Assert.Equal(PhaseState.Closed, Voting.StateAt(Now));
    }

    [Fact]
    public async Task An_open_host_call_and_voting_not_yet_open_both_close_and_voting_is_never_announced()
    {
        await new SetUpPhases(_repo, Phases).HandleAsync(
            new GameNightOpened(_night, new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, null, []) { OccurredAt = Now }, Ct);
        await _advance.AdvanceAsync(Ct);
        _repo.Events.Events.Clear();

        await Publish();
        _clock.Advance(TimeSpan.FromDays(1));
        await _advance.AdvanceAsync(Ct);

        Assert.Equal(PhaseState.Closed, HostCall.StateAt(Now));
        Assert.Equal(PhaseState.Closed, Voting.StateAt(Now));
        Assert.Equal(2, _repo.Events.Events.OfType<PhaseChanged>().Count());
        // Quiet: no "voting is open", and no "closed" announcement either; the tables published message is the one.
        Assert.DoesNotContain(_repo.Events.Events, e => e is PhaseOpened or PhaseClosed or PhaseClosingSoon);
    }

    [Fact]
    public async Task Publishing_again_changes_nothing_and_does_not_fail()
    {
        await OpenWithVotingOpen();
        await Publish();
        var closedAt = Voting.ClosesAt;
        var events = _repo.Events.Events.Count;
        _clock.Advance(TimeSpan.FromHours(1));

        await Publish(first: false);

        Assert.Equal(closedAt, Voting.ClosesAt);
        Assert.Equal(events, _repo.Events.Events.Count);
    }

    [Fact]
    public async Task A_night_with_no_phases_is_left_alone()
    {
        await Publish();

        Assert.Empty(_repo.Phases);
        Assert.Empty(_repo.Events.Events);
    }
}
