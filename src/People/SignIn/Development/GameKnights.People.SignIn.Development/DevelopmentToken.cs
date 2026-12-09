using System.Text.Encodings.Web;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameKnights.People.SignIn.Development;

/// <summary>
/// Development access token, standing in for the identity provider's tokens on the MCP server:
/// <c>Authorization: Bearer dev-{personId}</c> for a person with an account. Only a host running in
/// development registers it; the result is the same club claims the cookie sign-in gives.
/// </summary>
public sealed class DevelopmentToken(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IPeopleQueries people, IClubPrincipals principals)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "dev-token";

    public const string Prefix = "dev-";

    /// <summary>The token for a person with an account, for local tools and tests.</summary>
    public static string For(PersonId person) => Prefix + person.Value;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var token = header["Bearer ".Length..].Trim();
        if (!token.StartsWith(Prefix, StringComparison.Ordinal) || !Guid.TryParse(token[Prefix.Length..], out var id))
        {
            return AuthenticateResult.Fail("Not a development token.");
        }

        var person = await people.GetAsync(new PersonId(id), Context.RequestAborted);
        if (person is null || person.Kind != PersonKindDto.Account)
        {
            return AuthenticateResult.Fail("No account for that token.");
        }

        var principal = await principals.ForAsync(person, Context.RequestAborted);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName));
    }
}
