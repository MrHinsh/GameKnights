using System.Security.Claims;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Auth0;
using GameKnights.People.SignIn.Development;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace GameKnights.Api.Auth;

/// <summary>The club's cookie sign-in, shared by every sign-in option (Auth0 and the development sign-in).</summary>
public static class SignInEndpoints
{
    /// <summary>The role claim a system admin's cookie carries.</summary>
    public const string SystemAdminRole = "SystemAdmin";

    public static Task SignInPersonAsync(HttpContext http, PersonSummary person, RoleDto? role, bool systemAdmin = false) =>
        http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, ClubPrincipal(person, role, systemAdmin));

    public static ClaimsPrincipal ClubPrincipal(PersonSummary person, RoleDto? role, bool systemAdmin = false)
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

        // The System admin area (FR-050): its pages and the header's Admin link check this role.
        if (systemAdmin && role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, SystemAdminRole));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static IEndpointRouteBuilder MapSignInEndpoints(this IEndpointRouteBuilder app, bool development)
    {
        // The site's one sign-in link: whichever sign-in option is configured, then back to returnUrl (home by default).
        app.MapGet("/sign-in", (string? returnUrl) =>
            Results.Challenge(new AuthenticationProperties { RedirectUri = ReturnUrls.LocalOrHome(returnUrl) },
                [CookieAuthenticationDefaults.AuthenticationScheme]));

        app.MapPost("/auth/sign-out", async (HttpContext http, IAuthenticationSchemeProvider schemes) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            // Signing out also forgets the club link on this browser, so the plain home page shows and
            // nothing sends it on to the club's nights (hand test of 445c13e).
            AttendeeCookie.Forget(http);
            if (await schemes.GetSchemeAsync(Auth0SignIn.Scheme) is not null)
            {
                // Also ends the Auth0 session, which returns to the home page.
                return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" }, [Auth0SignIn.Scheme]);
            }

            return Results.Redirect("/");
        }).DisableAntiforgery();

        if (development)
        {
            // Never mapped outside development.
            app.MapDevelopmentSignIn();
        }

        return app;
    }
}

/// <summary>Keeps the cookie's role claims in step with the person's role in the club (FR-042).</summary>
public static class RoleRefresh
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        if (CurrentMember.Read(context.Principal) is not { } me)
        {
            return;
        }

        var services = context.HttpContext.RequestServices;
        var ct = context.HttpContext.RequestAborted;
        // The cookie's person must still exist and match the sign-in it was issued for. After the database
        // was replaced the id is stale: the sign-in identity finds the person it now belongs to.
        var people = services.GetRequiredService<IPeopleQueries>();
        var person = await people.GetAsync(me, ct);
        var identity = SignInIdentityClaims.Read(context.Principal);
        if (identity is { } signIn && await people.GetBySignInAsync(signIn.Provider, signIn.Subject, ct) is { } linked && linked.Id != person?.Id)
        {
            person = linked;
        }

        if (person is null)
        {
            // Nobody to be: signed out, so the next sign-in goes through the normal path (which links or creates the account).
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        var membership = services.GetRequiredService<IMembershipQueries>();
        var role = await membership.GetRoleAsync(person.Id, ct);
        var systemAdmin = role is not null && await membership.IsSystemAdminAsync(person.Id, ct);
        var had = context.Principal!.FindAll(ClaimTypes.Role).Select(c => c.Value).Order(StringComparer.Ordinal).ToList();
        var now = SignInEndpoints.ClubPrincipal(new PersonSummary(person.Id, "", PersonKindDto.Account), role, systemAdmin)
            .FindAll(ClaimTypes.Role).Select(c => c.Value).Order(StringComparer.Ordinal).ToList();
        if (person.Id == me && had.SequenceEqual(now))
        {
            return;
        }

        var name = person.Id == me ? context.Principal.FindFirst(ClaimTypes.Name)?.Value ?? person.DisplayName : person.DisplayName;
        var renewed = SignInEndpoints.ClubPrincipal(new PersonSummary(person.Id, name, PersonKindDto.Account), role, systemAdmin);
        if (identity is { } keep)
        {
            SignInIdentityClaims.Add(renewed, keep.Provider, keep.Subject);
        }

        context.ReplacePrincipal(renewed);
        context.ShouldRenew = true;
    }
}

/// <summary>The club's claims for a person: their id, name and role in the club (IClubPrincipals).</summary>
public sealed class ClubPrincipals(IMembershipQueries membership) : IClubPrincipals
{
    public async Task<ClaimsPrincipal> ForAsync(PersonSummary person, CancellationToken ct) =>
        SignInEndpoints.ClubPrincipal(person, await membership.GetRoleAsync(person.Id, ct), await membership.IsSystemAdminAsync(person.Id, ct));
}
