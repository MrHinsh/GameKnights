using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.Logging;

namespace GameKnights.GameNights.Application;

/// <summary>
/// Nominating a game signs the host up for the night (FR-012; NM-9): on the night's list, counted, seated and sent the
/// night's emails. Selection raises <see cref="HostNominated"/> with the nomination; GameNights signs the host up here,
/// through its own use case, and records the event in its own inbox (#120). A host already signed up is left as they
/// are; one merged into an account since is signed up as that account; a name-only host is signed up by the open link, anyone else as signed in. A refusal (for example a cancelled
/// night) is logged and the event is handled: the nomination stands, and nobody is signed up who would not be. Only when the
/// last place went in the moment since the offer was taken (<c>night-full</c>, <c>already-waiting</c> or <c>people-waiting</c>, #113) is Selection told, so the game goes too.
/// </summary>
public sealed class SignUpNominatedHost(IGameNightQueries nights, IGameNightRepository repo, ISignUpHost register, IPeopleQueries people, ILogger<SignUpNominatedHost> log)
    : IDomainEventHandler<HostNominated>
{
    public async Task HandleAsync(HostNominated domainEvent, CancellationToken cancellationToken)
    {
        // A name merged into an account since it nominated is that account now, whether or not its sign-up here has moved to it yet.
        var host = await people.GetAsync(domainEvent.Host, cancellationToken);
        var hostId = host?.Id ?? domainEvent.Host;
        var registered = await nights.GetRegistrationsAsync(domainEvent.GameNightId, cancellationToken);
        if (registered.Any(r => r.PersonId == hostId || r.PersonId == domainEvent.Host))
        {
            return;
        }

        var channel = host is { Kind: PersonKindDto.NameOnly } ? Channel.OpenLink : Channel.SignedIn;
        var result = await register.SignUpHostAsync(domainEvent.GameNightId, hostId, channel, domainEvent.ByOrganiser, cancellationToken);
        if (!result.IsSuccess)
        {
            log.LogWarning("The nominating host {Host} was not signed up for night {Night}: {Code}.",
                hostId, domainEvent.GameNightId, result.Refusal!.Code);
            if (result.Refusal.Code is "night-full" or "already-waiting" or "people-waiting")
            {
                repo.Outbox.Add(new HostRegistrationRefused(domainEvent.GameNightId, hostId, result.Refusal.Code) { OccurredAt = domainEvent.OccurredAt });
                await repo.SaveAsync(cancellationToken);
            }
        }
    }
}
