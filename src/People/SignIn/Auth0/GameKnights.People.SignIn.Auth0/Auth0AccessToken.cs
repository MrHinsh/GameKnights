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
            o.Events = new JwtBearerEvents { OnTokenValidated = SignInMemberAsync };
        });
    }

    /// <summary>Find or create the person for this Auth0 subject, then give them the club's claims.</summary>
    private static async Task SignInMemberAsync(TokenValidatedContext context)
    {
        var token = context.Principal!;
        var subject = token.FindFirstValue("sub");
        var email = token.FindFirstValue("email");
        var name = token.FindFirstValue("name");
        var ct = context.HttpContext.RequestAborted;
        if (string.IsNullOrEmpty(email))
        {
            // Access tokens often leave the profile out; the tenant's userinfo endpoint gives it for this token.
            (email, name) = await ProfileAsync(context, ct);
        }

        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email))
        {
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

    private static async Task<(string? Email, string? Name)> ProfileAsync(TokenValidatedContext context, CancellationToken ct)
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
        string? Read(string p) => json.RootElement.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        return (Read("email"), Read("name"));
    }
}
