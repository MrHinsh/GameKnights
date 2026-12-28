using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Domain.Phases;
using GameKnights.SharedKernel;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>#113, FR-008: free places are given while the host call or voting is open, and at no other time.</summary>
[Trait("Category", "Unit")]
public class NightPhaseStateTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PhaseTests.PhaseRepository _repo = new();
    private readonly FakeMembership _membership = new();

    [Fact]
    public async Task A_phase_is_open_while_games_are_offered_or_picked_and_at_no_other_time()
    {
        var ct = TestContext.Current.CancellationToken;
        var (night, organiser, now) = (GameNightId.New(), PersonId.New(), _clock.GetUtcNow());
        _membership.Roles[organiser] = RoleDto.Organiser;
        var list = DemocracyPhases.List(_repo, _membership, _clock);
        await new SetUpPhases(_repo, list).HandleAsync(new GameNightOpened(night, new DateOnly(2026, 12, 7), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, null,
            [new PhaseTimesDto("HostCall", now.AddHours(1), null)]) { OccurredAt = now }, ct);
        var control = new ControlPhases(_repo, new SelectionContext(_repo, _membership, _clock, list));
        var state = new NightPhaseState(_repo, _clock);

        Assert.False(await state.IsAnyPhaseOpenAsync(night, ct));
        await control.OpenAsync(night, "HostCall", organiser, ct);
        Assert.True(await state.IsAnyPhaseOpenAsync(night, ct));
        await control.CloseAsync(night, "HostCall", organiser, ct);
        Assert.True(await state.IsAnyPhaseOpenAsync(night, ct));
        await control.CloseAsync(night, "Voting", organiser, ct);
        Assert.False(await state.IsAnyPhaseOpenAsync(night, ct));
        await control.ReopenAsync(night, "HostCall", null, organiser, ct);
        Assert.True(await state.IsAnyPhaseOpenAsync(night, ct));
    }

    [Fact]
    public async Task A_phase_past_its_closing_time_is_not_open_though_nothing_has_closed_it()
    {
        var (night, now) = (GameNightId.New(), _clock.GetUtcNow());
        _repo.AddPhase(Phase.Create(night, "Voting", now.AddHours(-1), now.AddHours(1)));
        var state = new NightPhaseState(_repo, _clock);

        Assert.True(await state.IsAnyPhaseOpenAsync(night, TestContext.Current.CancellationToken));
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.False(await state.IsAnyPhaseOpenAsync(night, TestContext.Current.CancellationToken));
    }
}
