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

/// <summary>
/// The sign-in identity (provider and subject) the cookie was issued for, so a cookie whose person no
/// longer exists (a replaced database) can be re-resolved from the identity instead of the stale id.
/// </summary>
public static class SignInIdentityClaims
{
    public const string ProviderClaim = "sign_in_provider";
    public const string SubjectClaim = "sign_in_subject";

    public static ClaimsPrincipal Add(ClaimsPrincipal principal, string provider, string subject)
    {
        if (principal.Identity is ClaimsIdentity identity)
        {
            identity.AddClaim(new Claim(ProviderClaim, provider));
            identity.AddClaim(new Claim(SubjectClaim, subject));
        }

        return principal;
    }

    public static (string Provider, string Subject)? Read(ClaimsPrincipal? principal) =>
        principal?.FindFirst(ProviderClaim)?.Value is { Length: > 0 } p && principal.FindFirst(SubjectClaim)?.Value is { Length: > 0 } s
            ? (p, s)
            : null;
}
