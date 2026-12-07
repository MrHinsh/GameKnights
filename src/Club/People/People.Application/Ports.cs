namespace BoardGameClub.People.Application;

/// <summary>Who an identity provider says a signed-in user is.</summary>
public sealed record ExternalIdentity(string Provider, string Subject, string Email, string Name);

/// <summary>
/// Driven port: reads a signed-in user from the identity provider's claims (Entra External ID in Azure,
/// the development sign-in locally). Null when the claims don't identify anyone.
/// </summary>
public interface IIdentifyMembers
{
    ExternalIdentity? Identify(IReadOnlyDictionary<string, string> claims);
}
