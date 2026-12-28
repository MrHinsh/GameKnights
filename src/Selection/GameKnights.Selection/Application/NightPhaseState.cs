using GameKnights.GameNights.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Application;

/// <summary>
/// Whether any of a night's phases is open, for GameNights' people waiting (#113, FR-008): Selection owns the phases, and the
/// night's mode says what they are (Democracy: the host call and voting).
/// </summary>
public sealed class NightPhaseState(ISelectionRepository repo, TimeProvider clock) : INightPhaseState
{
    public async Task<bool> IsAnyPhaseOpenAsync(GameNightId nightId, CancellationToken ct) =>
        (await repo.GetPhasesAsync(nightId, ct)).Any(p => p.IsOpen(clock.GetUtcNow()));
}