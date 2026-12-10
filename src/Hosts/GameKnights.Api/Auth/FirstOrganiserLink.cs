using System.Security.Cryptography;
using System.Text;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Auth0;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication;

namespace GameKnights.Api.Auth;

/// <summary>
/// The deployment's first-organiser link, /setup/{token}. Setup-Environment.ps1 creates the token in
/// Key Vault (Organiser--SetupToken) and prints the link. The first person to open it signs in and
/// becomes the club's organiser; once the club is set up the link does nothing.
/// </summary>
public static class FirstOrganiserLink
{
    public static IEndpointRouteBuilder MapFirstOrganiserLink(this IEndpointRouteBuilder app)
    {
        app.MapGet("/setup/{token}", async (string token, HttpContext http, IConfiguration config, IMembershipQueries membership,
            ISetUpTheClub setUp, IPeopleQueries people, IAuthenticationSchemeProvider schemes, CancellationToken ct) =>
        {
            var expected = config["Organiser:SetupToken"];
            if (string.IsNullOrWhiteSpace(expected) || expected.StartsWith("@Microsoft.KeyVault", StringComparison.Ordinal)
                || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(expected)))
            {
                return Results.NotFound();
            }

            if ((await membership.GetClubSettingsAsync(ct)).SetUpComplete)
            {
                return Notice.Show("already-set-up");
            }

            var claim = http.User.FindFirst(CurrentMember.PersonIdClaim)?.Value;
            if (claim is null || !Guid.TryParse(claim, out var id))
            {
                // Sign in first, then come back here.
                return await SignInFirstAsync(token, schemes);
            }

            var person = await people.GetAsync(new PersonId(id), ct);
            if (person is null)
            {
                return await SignInFirstAsync(token, schemes);
            }

            // The club's name and every other setting are entered in the app, never at deploy (FR-036).
            var done = await setUp.SetUpAsync(person.Id, new ClubSettingsChange(), ct);
            if (!done.IsSuccess)
            {
                return Notice.Show(done.Refusal!.Code);
            }

            // New cookie, so the organiser role applies straight away.
            await SignInEndpoints.SignInPersonAsync(http, person, await membership.GetRoleAsync(person.Id, ct), await membership.IsSystemAdminAsync(person.Id, ct));
            // With no club name yet the first organiser lands on Club settings to enter it (Q3, 2026-12-10).
            return Results.Redirect(string.IsNullOrWhiteSpace(done.Value!.Name) ? "/organiser/club" : "/organiser");
        });
        return app;
    }

    /// <summary>Through Auth0 where it is set up; otherwise (development) the club's own sign-in page.</summary>
    private static async Task<IResult> SignInFirstAsync(string token, IAuthenticationSchemeProvider schemes)
    {
        var back = new AuthenticationProperties { RedirectUri = $"/setup/{Uri.EscapeDataString(token)}" };
        return await schemes.GetSchemeAsync(Auth0SignIn.Scheme) is not null ? Results.Challenge(back, [Auth0SignIn.Scheme]) : Results.Challenge(back);
    }
}
