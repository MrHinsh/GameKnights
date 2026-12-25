using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Application;

/// <summary>
/// Whether any of a night's phases is open, for GameNights' people waiting (#113, FR-008): Selection owns the phases, and the
/// night's mode says what they are (Democracy: the host call and voting).
/// </summary>
public sealed class NightPhaseState(ISelectionQueries selection) : INightPhaseState
{
    public async Task<bool> IsAnyPhaseOpenAsync(GameNightId nightId, CancellationToken ct) =>
        (await selection.GetPhasesAsync(nightId, ct)).Any(p => p.State == PhaseStateDto.Open);
}