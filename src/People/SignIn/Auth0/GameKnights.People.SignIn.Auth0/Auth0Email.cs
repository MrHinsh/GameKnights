using System.Security.Claims;
using System.Text.Json;
using GameKnights.People.Contracts;

namespace GameKnights.People.SignIn.Auth0;

/// <summary>
/// The email Auth0 gives, with its <c>email_verified</c> claim, for both the cookie sign-in and MCP access
/// tokens. A missing or false <c>email_verified</c> is unverified, so it never joins an existing account.
/// </summary>
public static class Auth0Email
{
    public static SignInEmail? From(ClaimsPrincipal token) =>
        From(token.FindFirstValue("email"), token.FindFirstValue("email_verified"));

    public static SignInEmail? From(string? email, string? emailVerified) =>
        string.IsNullOrEmpty(email)
            ? null
            : SignInEmail.FromProvider(email, string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase));

    /// <summary>The email from a userinfo response, where <c>email_verified</c> is a JSON boolean.</summary>
    public static SignInEmail? From(JsonElement userInfo)
    {
        var email = userInfo.TryGetProperty("email", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
        var verified = userInfo.TryGetProperty("email_verified", out var v) && v.ValueKind == JsonValueKind.True;
        return From(email, verified ? "true" : null);
    }
}
