using System.Net;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.People.SignIn.Development;

/// <summary>
/// Development sign-in: pick a seeded member, or sign in as someone new by email, standing in for the
/// identity provider. Only a host running in development maps it.
/// </summary>
public static class DevelopmentSignIn
{
    /// <summary>The sign-in provider name recorded on identities made here.</summary>
    public const string Provider = "development";

    public const string SignInPath = "/dev/sign-in";

    public static IServiceCollection AddDevelopmentSignIn(this IServiceCollection services) => services.AddSingleton<DevAccounts>();

    /// <summary>The development access token (Bearer dev-{personId}) for the MCP server.</summary>
    public static AuthenticationBuilder AddDevelopmentToken(this AuthenticationBuilder auth) =>
        auth.AddScheme<AuthenticationSchemeOptions, DevelopmentToken>(DevelopmentToken.SchemeName, "Development token", null);

    public static IEndpointRouteBuilder MapDevelopmentSignIn(this IEndpointRouteBuilder app)
    {
        app.MapGet(SignInPath, async (IPeopleQueries people, DevAccounts accounts, string? returnUrl, CancellationToken ct) =>
        {
            var back = string.IsNullOrEmpty(returnUrl) ? "" : "?returnUrl=" + Uri.EscapeDataString(returnUrl);
            var rows = new List<string>();
            foreach (var id in accounts.All)
            {
                var p = await people.GetAsync(id, ct);
                if (p is not null)
                {
                    rows.Add($"<li><form method=post action='/dev/sign-in/{id.Value}{WebUtility.HtmlEncode(back)}'><button>{WebUtility.HtmlEncode(p.DisplayName)}</button></form></li>");
                }
            }

            var action = "/dev/sign-in/new" + WebUtility.HtmlEncode(back);
            return Results.Content(
                "<!doctype html><html lang=en><meta name=viewport content='width=device-width, initial-scale=1'><title>Development sign-in</title>" +
                "<link rel=stylesheet href='/_content/Web/app.css'><main><h1>Development sign-in</h1>" +
                $"<h2>Sample members</h2><ul>{string.Concat(rows)}</ul>" +
                "<h2>Someone new</h2><p>Stands in for the identity provider: signs in with this email as if its one-time code was entered.</p>" +
                $"<form method=post action='{action}'><label for=email>Email</label><input id=email name=email type=email required autocomplete=email>" +
                "<label for=name>Name</label><input id=name name=name maxlength=40 autocomplete=name><button class=primary>Sign in</button></form></main>",
                "text/html");
        });

        app.MapPost("/dev/sign-in/new", async (HttpContext http, ISignIn signIn, IClubPrincipals principals, string? returnUrl, CancellationToken ct) =>
        {
            var form = await http.Request.ReadFormAsync(ct);
            var email = form["email"].ToString().Trim();
            var signedIn = await signIn.SignInAsync(Provider, email.ToLowerInvariant(), SignInEmail.Verified(email), form["name"].ToString(), ct);
            if (!signedIn.IsSuccess)
            {
                return Results.BadRequest(signedIn.Refusal!.Message);
            }

            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                SignInIdentityClaims.Add(await principals.ForAsync(signedIn.Value!, ct), Provider, email.ToLowerInvariant()));
            return Results.Redirect(ReturnUrls.LocalOrHome(returnUrl));
        }).DisableAntiforgery();

        app.MapPost("/dev/sign-in/{personId:guid}", async (Guid personId, HttpContext http, IPeopleQueries people, IClubPrincipals principals, string? returnUrl, CancellationToken ct) =>
        {
            var person = await people.GetAsync(new PersonId(personId), ct);
            if (person is null || person.Kind != PersonKindDto.Account)
            {
                return Results.NotFound();
            }

            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, await principals.ForAsync(person, ct));
            return Results.Redirect(ReturnUrls.LocalOrHome(returnUrl));
        }).DisableAntiforgery();

        return app;
    }
}
