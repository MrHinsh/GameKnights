using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Application;

/// <summary>
/// Whether a night's voting is open, for GameNights' people waiting (#113, FR-008): Selection owns the phases, and the night's
/// mode says which of them is voting (the one participant choice runs).
/// </summary>
public sealed class NightVotingState(ISelectionQueries selection) : INightVotingState
{
    public async Task<bool> IsVotingOpenAsync(GameNightId nightId, CancellationToken ct)
    {
        var voting = NightPhaseList.VotingPhase(await selection.GetPhaseListAsync(nightId, ct));
        return voting is not null && (await selection.GetPhasesAsync(nightId, ct)).Any(p => p.Kind == voting && p.State == PhaseStateDto.Open);
    }
}