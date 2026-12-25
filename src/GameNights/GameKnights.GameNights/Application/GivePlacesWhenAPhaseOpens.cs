using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Application;

/// <summary>
/// A phase opens or reopens while anyone waits and places are free: the first people waiting get those places at once
/// (#113, FR-008). Selection owns the phases and says so with <see cref="PhaseOpenedOrReopened"/>; whether one is still open
/// when this runs is asked through <see cref="INightPhaseState"/>. Safe to run twice: nobody moves up without a place.
/// </summary>
public sealed class GivePlacesWhenAPhaseOpens(IGameNightRepository nights, INightPhaseState phases, TimeProvider clock) : IDomainEventHandler<PhaseOpenedOrReopened>
{
    public Task HandleAsync(PhaseOpenedOrReopened domainEvent, CancellationToken cancellationToken) =>
        nights.InTurnAsync(() => GiveAsync(domainEvent, cancellationToken), cancellationToken);

    private async Task<bool> GiveAsync(PhaseOpenedOrReopened domainEvent, CancellationToken cancellationToken)
    {
        if (await nights.GetAsync(domainEvent.GameNightId, cancellationToken) is not { Status: GameNightStatus.Open } night
            || night.WaitingList.Count == 0
            || !await phases.IsAnyPhaseOpenAsync(night.Id, cancellationToken))
        {
            return false;
        }

        RegisterUseCase.GiveFreePlaces(night, nights.Outbox, clock.GetUtcNow());
        await nights.SaveAsync(cancellationToken);
        return true;
    }
}