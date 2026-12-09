using System.Security.Claims;

namespace GameKnights.People.Contracts;

/// <summary>
/// The club's own sign-in: the claims a signed-in person carries in the club's cookie (who they are,
/// and their role here). GameKnights.Api supplies it; each sign-in option (People.SignIn slot) proves
/// who someone is, then signs them in with the principal this returns.
/// </summary>
public interface IClubPrincipals
{
    Task<ClaimsPrincipal> ForAsync(PersonSummary person, CancellationToken ct);
}
