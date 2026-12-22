using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.Logging;

namespace GameKnights.Selection.Application;

/// <summary>
/// The last place went before a nominating host could be signed up (#113, FR-008): GameNights says so, and the games they
/// offered come back off the night, so nobody hosts without a place. Someone who has a place by now keeps theirs.
/// </summary>
public sealed class TakeBackUnplacedHostsGames(ISelectionRepository repo, INominate nominate, IGameNightQueries nights, ILogger<TakeBackUnplacedHostsGames> log)
    : IDomainEventHandler<HostRegistrationRefused>
{
    public async Task HandleAsync(HostRegistrationRefused domainEvent, CancellationToken cancellationToken)
    {
        if ((await nights.GetRegistrationsAsync(domainEvent.GameNightId, cancellationToken)).Any(r => r.PersonId == domainEvent.Host))
        {
            return;
        }

        foreach (var offer in (await repo.GetNominationsAsync(domainEvent.GameNightId, cancellationToken)).Where(n => n.HostPersonId == domainEvent.Host && !n.Withdrawn).ToList())
        {
            var taken = await nominate.WithdrawAsync(domainEvent.GameNightId, offer.Id, null, Channel.System, cancellationToken);
            if (!taken.IsSuccess)
            {
                log.LogWarning("The game offered by {Host} for night {Night}, who has no place, was not taken back: {Code}.",
                    domainEvent.Host, domainEvent.GameNightId, taken.Refusal!.Code);
            }
        }
    }
}