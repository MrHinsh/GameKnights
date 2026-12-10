using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Application;

/// <summary>
/// Nominating a game signs the host up for the night (FR-012; NM-9): on the night's list, counted, seated
/// and sent the night's emails; the game also counts as one of their picks (host default picks). The
/// nomination is saved first; this handler then signs up through GameNights' own use case, so no use case
/// writes two modules' data. A host who is already signed up is left as they are.
/// </summary>
public sealed class SignUpNominatingHost(IGameNightQueries nights, IRegister register, IPeopleQueries people) : IDomainEventHandler<GamesOffered>
{
    public async Task HandleAsync(GamesOffered domainEvent, CancellationToken cancellationToken)
    {
        var registered = await nights.GetRegistrationsAsync(domainEvent.GameNightId, cancellationToken);
        if (registered.Any(r => r.PersonId == domainEvent.Host))
        {
            return;
        }

        var host = await people.GetAsync(domainEvent.Host, cancellationToken);
        var channel = host is { Kind: PersonKindDto.NameOnly } ? Channel.OpenLink : Channel.SignedIn;
        await register.RegisterAsync(domainEvent.GameNightId, domainEvent.Host, domainEvent.Host, channel, cancellationToken);
    }
}
