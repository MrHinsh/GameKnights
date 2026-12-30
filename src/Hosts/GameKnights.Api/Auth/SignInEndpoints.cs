using System.Security.Claims;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Auth0;
using GameKnights.People.SignIn.Development;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.StaticAssets;

namespace GameKnights.Api.Auth;

/// <summary>The club's cookie sign-in, shared by every sign-in option (Auth0 and the development sign-in).</summary>
public static class SignInEndpoints
{
    /// <summary>The role claim every member's cookie carries, an organiser's included.</summary>
    public const string MemberRole = "Member";

    /// <summary>The role claim a system admin's cookie carries.</summary>
    public const string SystemAdminRole = "SystemAdmin";

    /// <summary>
    /// A new cookie for the person signed in on this request, carrying their role. It keeps the sign-in it was issued for, which
    /// finds them again after the database is replaced (RoleRefresh).
    /// </summary>
    public static Task SignInPersonAsync(HttpContext http, PersonSummary person, RoleDto? role, bool systemAdmin = false)
    {
        var principal = ClubPrincipal(person, role, systemAdmin);
        if (CurrentMember.Read(http.User) == person.Id && SignInIdentityClaims.Read(http.User) is { } signIn)
        {
            SignInIdentityClaims.Add(principal, signIn.Provider, signIn.Subject);
        }

        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
    }

    public static ClaimsPrincipal ClubPrincipal(PersonSummary person, RoleDto? role, bool systemAdmin = false)
    {
        var claims = new List<Claim>
        {
            new(CurrentMember.PersonIdClaim, person.Id.Value.ToString()),
            new(ClaimTypes.Name, person.DisplayName),
        };
        claims.AddRange(RoleClaims(role));

        // The System admin area (FR-050): its pages and the header's Admin link check this role.
        if (systemAdmin && role is not null)
        {
            claims.Add(new Claim(ClaimTypes.Role, SystemAdminRole));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    /// <summary>The claims for a role in the club: none for someone who is not a member.</summary>
    public static IEnumerable<Claim> RoleClaims(RoleDto? role)
    {
        if (role is not null)
        {
            yield return new Claim(ClaimTypes.Role, MemberRole);
        }

        if (role == RoleDto.Organiser)
        {
            yield return new Claim(ClaimTypes.Role, "Organiser");
        }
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
        // The site's own scripts, styles and pictures are the same for everyone: nothing about who is asking is read.
        // Asked of the endpoint and not of the address, so a page whose address looks like a file is still checked.
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<StaticAssetDescriptor>() is not null)
        {
            return;
        }

        if (CurrentMember.Read(context.Principal) is not { } me)
        {
            return;
        }

        var services = context.HttpContext.RequestServices;
        var ct = context.HttpContext.RequestAborted;
        // The cookie's person must still exist and match the sign-in it was issued for. After the database
        // was replaced the id is stale: the sign-in identity finds the person it now belongs to. So the sign-in is asked
        // first, and the id only when it finds nobody.
        var people = services.GetRequiredService<IPeopleQueries>();
        var identity = SignInIdentityClaims.Read(context.Principal);
        var person = identity is { } signIn ? await people.GetBySignInAsync(signIn.Provider, signIn.Subject, ct) : null;
        person ??= await people.GetAsync(me, ct);

        if (person is null)
        {
            // Nobody to be: signed out, so the next sign-in goes through the normal path (which links or creates the account).
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        var membership = services.GetRequiredService<IMembershipQueries>();
        var (role, systemAdmin) = await membership.RoleOfAsync(person.Id, ct);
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
    public async Task<ClaimsPrincipal> ForAsync(PersonSummary person, CancellationToken ct)
    {
        var (role, systemAdmin) = await membership.RoleOfAsync(person.Id, ct);
        return SignInEndpoints.ClubPrincipal(person, role, systemAdmin);
    }
}

internal static class RoleOf
{
    /// <summary>One person's role, null when they are not a member, and whether they are a system admin, from one query.</summary>
    public static async Task<(RoleDto? Role, bool IsSystemAdmin)> RoleOfAsync(this IMembershipQueries membership, PersonId person, CancellationToken ct) =>
        (await membership.GetRolesAsync([person], ct)).TryGetValue(person, out var r) ? (r.Role, r.IsSystemAdmin) : (null, false);
}
