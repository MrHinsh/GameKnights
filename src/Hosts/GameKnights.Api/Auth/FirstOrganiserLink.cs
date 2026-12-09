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
            ISetUpTheClub setUp, IPeopleQueries people, CancellationToken ct) =>
        {
            var expected = config["Organiser:SetupToken"];
            if (string.IsNullOrWhiteSpace(expected) || expected.StartsWith("@Microsoft.KeyVault", StringComparison.Ordinal)
                || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(expected)))
            {
                return Results.NotFound();
            }

            if ((await membership.GetClubSettingsAsync(ct)).SetUpComplete)
            {
                return Page("This club is already set up", "Ask an organiser for access.");
            }

            var claim = http.User.FindFirst(CurrentMember.PersonIdClaim)?.Value;
            if (claim is null || !Guid.TryParse(claim, out var id))
            {
                // Sign in first, then come back here.
                return Results.Challenge(new AuthenticationProperties { RedirectUri = $"/setup/{Uri.EscapeDataString(token)}" }, [Auth0SignIn.Scheme]);
            }

            var person = await people.GetAsync(new PersonId(id), ct);
            if (person is null)
            {
                return Results.Challenge(new AuthenticationProperties { RedirectUri = $"/setup/{Uri.EscapeDataString(token)}" }, [Auth0SignIn.Scheme]);
            }

            var done = await setUp.SetUpAsync(person.Id, new ClubSettingsChange(Name: config["Club:Name"] ?? "Board game club"), ct);
            if (!done.IsSuccess)
            {
                return Page("Couldn't set up the club", done.Refusal!.Message);
            }

            // New cookie, so the organiser role applies straight away.
            await SignInEndpoints.SignInPersonAsync(http, person, await membership.GetRoleAsync(person.Id, ct));
            return Results.Redirect("/organiser");
        });
        return app;
    }

    private static IResult Page(string title, string message) => Results.Content(
        "<!doctype html><html lang=en><meta name=viewport content='width=device-width, initial-scale=1'>" +
        $"<title>{System.Net.WebUtility.HtmlEncode(title)}</title><link rel=stylesheet href='/_content/Web/app.css'>" +
        $"<main><h1>{System.Net.WebUtility.HtmlEncode(title)}</h1><p>{System.Net.WebUtility.HtmlEncode(message)}</p></main>",
        "text/html");
}
