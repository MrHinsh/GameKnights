using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Application;

/// <summary>Whether a night's voting is open, for GameNights' reserves (#113, FR-008): Selection owns the phases.</summary>
public sealed class NightVotingState(ISelectionQueries selection) : INightVotingState
{
    public async Task<bool> IsVotingOpenAsync(GameNightId nightId, CancellationToken ct) =>
        (await selection.GetPhasesAsync(nightId, ct)).Any(p => p.Kind == "Voting" && p.State == PhaseStateDto.Open);
}
