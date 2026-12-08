using System.Security.Claims;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.People.Contracts;
using BoardGameClub.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace BoardGameClub.App.Auth;

/// <summary>Cookie sign-in shared by the real (Entra) and development sign-in.</summary>
public static class SignInEndpoints
{
    public const string DevelopmentProvider = "development";

    public static Task SignInPersonAsync(HttpContext http, PersonSummary person, RoleDto? role) =>
        http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, ClubPrincipal(person, role));

    public static ClaimsPrincipal ClubPrincipal(PersonSummary person, RoleDto? role)
    {
        var claims = new List<Claim>
        {
            new(CurrentMember.PersonIdClaim, person.Id.Value.ToString()),
            new(ClaimTypes.Name, person.DisplayName),
        };
        if (role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Member"));
        }

        if (role == RoleDto.Organiser)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Organiser"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static IEndpointRouteBuilder MapSignInEndpoints(this IEndpointRouteBuilder app, bool development)
    {
        app.MapPost("/auth/sign-out", async (HttpContext http, IAuthenticationSchemeProvider schemes) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (await schemes.GetSchemeAsync(Auth0SignIn.Scheme) is not null)
            {
                // Also ends the Auth0 session, which returns to the home page.
                return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" }, [Auth0SignIn.Scheme]);
            }

            return Results.Redirect("/");
        }).DisableAntiforgery();

        if (!development)
        {
            return app;
        }

        // Development sign-in: pick a seeded member. Never mapped outside development.
        app.MapGet("/dev/sign-in", async (IPeopleQueries people, Persistence.DevAccounts accounts, string? returnUrl, CancellationToken ct) =>
        {
            var back = string.IsNullOrEmpty(returnUrl) ? "" : "?returnUrl=" + Uri.EscapeDataString(returnUrl);
            var rows = new List<string>();
            foreach (var id in accounts.All)
            {
                var p = await people.GetAsync(id, ct);
                if (p is not null)
                {
                    rows.Add($"<li><form method=post action='/dev/sign-in/{id.Value}{System.Net.WebUtility.HtmlEncode(back)}'><button>{System.Net.WebUtility.HtmlEncode(p.DisplayName)}</button></form></li>");
                }
            }

            var action = "/dev/sign-in/new" + System.Net.WebUtility.HtmlEncode(back);
            return Results.Content(
                "<!doctype html><html lang=en><meta name=viewport content='width=device-width, initial-scale=1'><title>Development sign-in</title>" +
                "<link rel=stylesheet href='/_content/Web/app.css'><main><h1>Development sign-in</h1>" +
                $"<h2>Sample members</h2><ul>{string.Concat(rows)}</ul>" +
                "<h2>Someone new</h2><p>Stands in for the identity provider: signs in with this email as if its one-time code was entered.</p>" +
                $"<form method=post action='{action}'><label for=email>Email</label><input id=email name=email type=email required autocomplete=email>" +
                "<label for=name>Name</label><input id=name name=name maxlength=40 autocomplete=name><button class=primary>Sign in</button></form></main>",
                "text/html");
        });

        app.MapPost("/dev/sign-in/new", async (HttpContext http, ISignIn signIn, IMembershipQueries membership, string? returnUrl, CancellationToken ct) =>
        {
            var form = await http.Request.ReadFormAsync(ct);
            var email = form["email"].ToString().Trim();
            var signedIn = await signIn.SignInAsync(DevelopmentProvider, email.ToLowerInvariant(), email, form["name"].ToString(), ct);
            if (!signedIn.IsSuccess)
            {
                return Results.BadRequest(signedIn.Refusal!.Message);
            }

            await SignInPersonAsync(http, signedIn.Value!, await membership.GetRoleAsync(signedIn.Value!.Id, ct));
            return Results.Redirect(LocalOrHome(returnUrl));
        }).DisableAntiforgery();

        app.MapPost("/dev/sign-in/{personId:guid}", async (Guid personId, HttpContext http, IPeopleQueries people, IMembershipQueries membership, string? returnUrl, CancellationToken ct) =>
        {
            var person = await people.GetAsync(new PersonId(personId), ct);
            if (person is null || person.Kind != PersonKindDto.Account)
            {
                return Results.NotFound();
            }

            await SignInPersonAsync(http, person, await membership.GetRoleAsync(person.Id, ct));
            return Results.Redirect(LocalOrHome(returnUrl));
        }).DisableAntiforgery();

        return app;
    }

    public static string LocalOrHome(string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//", StringComparison.Ordinal) || returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            ? "/"
            : returnUrl;
}
