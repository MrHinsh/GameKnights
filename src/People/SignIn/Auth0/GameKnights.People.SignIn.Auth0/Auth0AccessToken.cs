using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using GameKnights.People.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.People.SignIn.Auth0;

/// <summary>
/// Access tokens from the deployment's Auth0 tenant, for the MCP server: an AI assistant signs the person
/// in with Auth0 (OAuth) and sends the token on each call. The token is validated against the tenant and
/// its subject mapped to the person exactly as the cookie sign-in does (ISignIn with Auth0's subject and
/// email), so the same account is used whichever way someone arrives.
/// </summary>
public static class Auth0AccessToken
{
    public const string Scheme = "auth0-token";

    private static readonly HttpClient UserInfo = new() { Timeout = TimeSpan.FromSeconds(15) };

    /// <summary>The Auth0 tenant (the OAuth authorization server), when one is configured.</summary>
    public static Uri? Authority(IConfiguration config) =>
        string.IsNullOrWhiteSpace(config["Auth0:Domain"]) ? null : new Uri($"https://{config["Auth0:Domain"]}/");

    /// <summary>
    /// Auth0:Audience is the API identifier the tenant issues MCP tokens for (Setup-Environment.ps1 sets it
    /// to the site's /mcp address); without a tenant the scheme is added but accepts nothing.
    /// </summary>
    public static AuthenticationBuilder AddAuth0AccessToken(this AuthenticationBuilder auth, IConfiguration config)
    {
        var authority = Authority(config);
        return auth.AddJwtBearer(Scheme, o =>
        {
            o.MapInboundClaims = false;
            if (authority is null)
            {
                o.Events = new JwtBearerEvents { OnMessageReceived = c => { c.NoResult(); return Task.CompletedTask; } };
                return;
            }

            o.Authority = authority.ToString();
            o.Audience = config["Auth0:Audience"];
            o.Events = new JwtBearerEvents
            {
                OnTokenValidated = SignInMemberAsync,
                // Why an assistant's token was refused, without the token itself (an expired, wrong-audience or opaque token).
                OnAuthenticationFailed = c =>
                {
                    c.HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>()
                        .CreateLogger("GameKnights.Mcp.AccessToken")
                        .LogWarning("MCP access token refused: {Reason}", c.Exception.GetType().Name + ": " + c.Exception.Message);
                    return Task.CompletedTask;
                },
            };
        });
    }

    /// <summary>Find or create the person for this Auth0 subject, then give them the club's claims.</summary>
    private static async Task SignInMemberAsync(TokenValidatedContext context)
    {
        var token = context.Principal!;
        var subject = token.FindFirstValue("sub");
        var email = Auth0Email.From(token);
        var name = token.FindFirstValue("name");
        var ct = context.HttpContext.RequestAborted;
        if (email is null || string.IsNullOrEmpty(token.FindFirstValue("email_verified")))
        {
            // Access tokens often leave the profile out; the tenant's userinfo endpoint gives it, with email_verified, for this token.
            var (profileEmail, profileName) = await ProfileAsync(context, ct);
            if (profileEmail is not null)
            {
                (email, name) = (profileEmail, profileName ?? name);
            }
        }

        var services0 = context.HttpContext.RequestServices;
        if (!string.IsNullOrEmpty(subject) && email is null
            && await services0.GetRequiredService<IPeopleQueries>().GetBySignInAsync(Auth0SignIn.Provider, subject, ct) is { } known)
        {
            // Assistants often ask only for offline_access, so the token carries no email and userinfo refuses it.
            // Someone who has signed in on the site with this same Auth0 identity is known by it: no email needed.
            context.Principal = await services0.GetRequiredService<IClubPrincipals>().ForAsync(known, ct);
            return;
        }

        if (string.IsNullOrEmpty(subject) || email is null)
        {
            context.HttpContext.RequestServices.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>()
                .CreateLogger("GameKnights.Mcp.AccessToken")
                .LogWarning("MCP access token refused: no email from the token or userinfo (scope: {Scope})", token.FindFirstValue("scope"));
            context.Fail("Auth0 did not give an email address.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var signedIn = await services.GetRequiredService<ISignIn>().SignInAsync(Auth0SignIn.Provider, subject, email, name ?? "", ct);
        if (!signedIn.IsSuccess)
        {
            context.Fail(signedIn.Refusal!.Message);
            return;
        }

        context.Principal = await services.GetRequiredService<IClubPrincipals>().ForAsync(signedIn.Value!, ct);
    }

    private static async Task<(SignInEmail? Email, string? Name)> ProfileAsync(TokenValidatedContext context, CancellationToken ct)
    {
        var raw = context.HttpContext.Request.Headers.Authorization.ToString();
        if (!raw.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return (null, null);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(context.Options.Authority!), "userinfo"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", raw["Bearer ".Length..].Trim());
        using var response = await UserInfo.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            return (null, null);
        }

        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var name = json.RootElement.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        return (Auth0Email.From(json.RootElement), name);
    }
}
