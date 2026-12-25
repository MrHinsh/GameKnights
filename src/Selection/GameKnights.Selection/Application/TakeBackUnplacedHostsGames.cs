using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Application;

/// <summary>
/// The last place went before a nominating host could be signed up (#113, FR-008): GameNights says so, and the games they
/// offered come back off the night, so nobody hosts without a place. Someone who has a place by now keeps theirs. It is one
/// turn: every game comes back or none does, and when one can't, the failure makes the dispatcher deliver the event again.
/// </summary>
public sealed class TakeBackUnplacedHostsGames(ISelectionRepository repo, INominate nominate, IGameNightQueries nights, IPeopleQueries people) : IDomainEventHandler<HostRegistrationRefused>
{
    public Task HandleAsync(HostRegistrationRefused domainEvent, CancellationToken cancellationToken) =>
        repo.InTurnAsync(() => TakeBackAsync(domainEvent, cancellationToken), cancellationToken);

    private async Task<bool> TakeBackAsync(HostRegistrationRefused e, CancellationToken ct)
    {
        // A name merged into an account: the refusal, the place and the games may each still be under the name, or already under the account.
        var now = (await people.GetAsync(e.Host, ct))?.Id ?? e.Host;
        foreach (var place in await nights.GetRegistrationsAsync(e.GameNightId, ct))
        {
            if (place.PersonId == e.Host || place.PersonId == now || (await people.GetAsync(place.PersonId, ct))?.Id == now)
            {
                return false;
            }
        }

        foreach (var offer in (await repo.GetNominationsAsync(e.GameNightId, ct)).Where(n => !n.Withdrawn).ToList())
        {
            if (offer.HostPersonId != e.Host && offer.HostPersonId != now && (await people.GetAsync(offer.HostPersonId, ct))?.Id != now)
            {
                continue;
            }

            var taken = await nominate.WithdrawAsync(e.GameNightId, offer.Id, null, Channel.System, ct);
            if (!taken.IsSuccess)
            {
                throw new InvalidOperationException(
                    $"The game offered by {e.Host} for night {e.GameNightId}, who has no place, could not be taken back: {taken.Refusal!.Code}.");
            }
        }

        return true;
    }
}
