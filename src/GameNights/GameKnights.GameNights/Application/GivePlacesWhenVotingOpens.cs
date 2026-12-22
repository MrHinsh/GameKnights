using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Application;

/// <summary>
/// Voting opens or reopens while anyone waits and places are free: the first people waiting get those places at once
/// (#113, FR-008). Selection owns the phases and says so with <see cref="VotingOpened"/>; whether voting is still open
/// when this runs is asked through <see cref="INightVotingState"/>. Safe to run twice: nobody moves up without a place.
/// </summary>
public sealed class GivePlacesWhenVotingOpens(IGameNightRepository nights, INightVotingState voting, TimeProvider clock) : IDomainEventHandler<VotingOpened>
{
    public async Task HandleAsync(VotingOpened domainEvent, CancellationToken cancellationToken)
    {
        if (await nights.GetAsync(domainEvent.GameNightId, cancellationToken) is not { Status: GameNightStatus.Open } night
            || night.WaitingList.Count == 0
            || !await voting.IsVotingOpenAsync(night.Id, cancellationToken))
        {
            return;
        }

        RegisterUseCase.GiveFreePlaces(night, nights.Outbox, clock.GetUtcNow());
        await nights.SaveAsync(cancellationToken);
    }
}