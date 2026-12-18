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
/// are; a name-only host is signed up by the open link, anyone else as signed in. A refusal (for example a cancelled
/// night) is logged and the event is handled: the nomination stands, and nobody is signed up who would not be.
/// </summary>
public sealed class SignUpNominatedHost(IGameNightQueries nights, IRegister register, IPeopleQueries people, ILogger<SignUpNominatedHost> log)
    : IDomainEventHandler<HostNominated>
{
    public async Task HandleAsync(HostNominated domainEvent, CancellationToken cancellationToken)
    {
        var registered = await nights.GetRegistrationsAsync(domainEvent.GameNightId, cancellationToken);
        if (registered.Any(r => r.PersonId == domainEvent.Host))
        {
            return;
        }

        var host = await people.GetAsync(domainEvent.Host, cancellationToken);
        var channel = host is { Kind: PersonKindDto.NameOnly } ? Channel.OpenLink : Channel.SignedIn;
        var result = await register.RegisterAsync(domainEvent.GameNightId, domainEvent.Host, domainEvent.Host, channel, cancellationToken);
        if (!result.IsSuccess)
        {
            log.LogWarning("The nominating host {Host} was not signed up for night {Night}: {Code}.",
                domainEvent.Host, domainEvent.GameNightId, result.Refusal!.Code);
        }
    }
}
