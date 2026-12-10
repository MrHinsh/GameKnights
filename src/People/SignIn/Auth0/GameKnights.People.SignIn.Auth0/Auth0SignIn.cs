using System.Security.Claims;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.People.SignIn.Auth0;

/// <summary>
/// Sign-in through the deployment's own Auth0 tenant (emailed code, Google, Microsoft), set up by
/// Setup-Environment.ps1. Auth0 proves who someone is; the club's own cookie carries who they are here.
/// </summary>
public static class Auth0SignIn
{
    public const string Scheme = "auth0";
    public const string Provider = "auth0";

    public const string SignInPath = "/auth/sign-in";

    public static AuthenticationBuilder AddAuth0(this AuthenticationBuilder auth, IConfiguration config)
    {
        var domain = config["Auth0:Domain"];
        if (string.IsNullOrWhiteSpace(domain))
        {
            return auth;
        }

        return auth.AddOpenIdConnect(Scheme, o =>
        {
            o.Authority = $"https://{domain}/";
            o.ClientId = config["Auth0:ClientId"];
            o.ClientSecret = config["Auth0:ClientSecret"];
            o.ResponseType = "code";
            o.Scope.Clear();
            o.Scope.Add("openid");
            o.Scope.Add("profile");
            o.Scope.Add("email");
            o.CallbackPath = "/signin-oidc";
            o.SignedOutCallbackPath = "/signout-callback-oidc";
            o.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            o.MapInboundClaims = false;
            o.Events = new OpenIdConnectEvents
            {
                OnTokenValidated = SignInMemberAsync,
                // Auth0 returns to the callback without the sign-out's state, so the handler would end on
                // an empty page: the person lands on Home, signed out (the cookie was cleared before leaving).
                OnSignedOutCallbackRedirect = SignedOutToHome,
                // A sign-in method that fails at Auth0 shows a page, not a server error.
                OnRemoteFailure = context =>
                {
                    // The screens' notice page, in the club's theme.
                    context.Response.Redirect("/notice/sign-in-failed");
                    context.HandleResponse();
                    return Task.CompletedTask;
                },
                // Auth0 ends its own session at /v2/logout, then returns to the club.
                OnRedirectToIdentityProviderForSignOut = context =>
                {
                    var back = $"{context.Request.Scheme}://{context.Request.Host}{context.Options.SignedOutCallbackPath}";
                    context.Response.Redirect(
                        $"https://{domain}/v2/logout?client_id={Uri.EscapeDataString(context.Options.ClientId!)}&returnTo={Uri.EscapeDataString(back)}");
                    context.HandleResponse();
                    return Task.CompletedTask;
                },
            };
        });
    }

    /// <summary>Find or create the person for this Auth0 identity and give them the club's claims.</summary>
    private static async Task SignInMemberAsync(TokenValidatedContext context)
    {
        var token = context.Principal!;
        var subject = token.FindFirstValue("sub");
        var email = token.FindFirstValue("email");
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(email))
        {
            context.Fail("Auth0 did not give an email address.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var ct = context.HttpContext.RequestAborted;
        var signedIn = await services.GetRequiredService<ISignIn>()
            .SignInAsync(Provider, subject, email, token.FindFirstValue("name") ?? "", ct,
                emailVerified: string.Equals(token.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase));
        if (!signedIn.IsSuccess)
        {
            context.Fail(signedIn.Refusal!.Message);
            return;
        }

        context.Principal = SignInIdentityClaims.Add(
            await services.GetRequiredService<IClubPrincipals>().ForAsync(signedIn.Value!, ct), Provider, subject);
    }

    /// <summary>After Auth0's logout: Home, signed out.</summary>
    public static Task SignedOutToHome(RemoteSignOutContext context)
    {
        context.Response.Redirect("/");
        context.HandleResponse();
        return Task.CompletedTask;
    }

    public static IEndpointRouteBuilder MapAuth0Endpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(SignInPath, (string? returnUrl) =>
            Results.Challenge(new AuthenticationProperties { RedirectUri = ReturnUrls.LocalOrHome(returnUrl) }, [Scheme]));
        // Older links to the failure page land on the themed notice.
        app.MapGet("/auth/sign-in-failed", () => Results.Redirect("/notice/sign-in-failed"));
        return app;
    }
}
