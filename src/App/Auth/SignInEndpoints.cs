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

    public static async Task SignInPersonAsync(HttpContext http, PersonSummary person, RoleDto? role)
    {
        var claims = new List<Claim>
        {
            new(CurrentMember.PersonIdClaim, person.Id.Value.ToString()),
            new(ClaimTypes.Name, person.DisplayName),
        };
        if (role == RoleDto.Organiser)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Organiser"));
        }

        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
    }

    public static IEndpointRouteBuilder MapSignInEndpoints(this IEndpointRouteBuilder app, bool development)
    {
        app.MapPost("/auth/sign-out", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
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

            return Results.Content($"<!doctype html><title>Development sign-in</title><h1>Development sign-in</h1><ul>{string.Concat(rows)}</ul>", "text/html");
        });

        app.MapPost("/dev/sign-in/{personId:guid}", async (Guid personId, HttpContext http, IPeopleQueries people, IMembershipQueries membership, string? returnUrl, CancellationToken ct) =>
        {
            var person = await people.GetAsync(new PersonId(personId), ct);
            if (person is null || person.Kind != PersonKindDto.Account)
            {
                return Results.NotFound();
            }

            await SignInPersonAsync(http, person, await membership.GetRoleAsync(person.Id, ct));
            return Results.Redirect(string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//", StringComparison.Ordinal) ? "/" : returnUrl);
        }).DisableAntiforgery();

        return app;
    }
}
