using System.Net;
using BoardGameClub.App.Auth;
using BoardGameClub.App.Screens;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.People.Contracts;
using BoardGameClub.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace BoardGameClub.App.Endpoints;

/// <summary>contracts/http-api.md: the invite landing (Members) and open-link control and people (Organisers).</summary>
public static class MemberEndpoints
{
    public sealed record NameBody(string Name);

    public sealed record MergeBody(Guid AccountId);

    public static IEndpointRouteBuilder MapMemberEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Organisers").DisableAntiforgery();

        api.MapGet("/members", async (MembersScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));

        api.MapPost("/game-nights/{id:guid}/open-link/replace", async (Guid id, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.ReplaceOpenLinkAsync(new GameNightId(id), ct)));

        api.MapPost("/game-nights/{id:guid}/open-link/close", async (Guid id, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.CloseOpenLinkAsync(new GameNightId(id), ct)));

        api.MapPost("/people/name-only", async (NameBody body, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.AddNameOnlyAsync(body.Name, ct)));

        api.MapPost("/people/{id:guid}/merge", async (Guid id, MergeBody body, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.MergeAsync(new PersonId(id), new PersonId(body.AccountId), ct)));

        // The invite landing: sign in first (the cookie challenge returns here), then join.
        app.MapGet("/join/{invite}", async (string invite, HttpContext http, IInvitations invitations, IPeopleQueries people, CancellationToken ct) =>
        {
            if (!invitations.IsInvite(invite))
            {
                return Page("Invite link not valid", "This invite link isn't valid. Ask an organiser for the latest one.", StatusCodes.Status404NotFound);
            }

            if (CurrentMember.Read(http.User) is not { } me || await people.GetAsync(me, ct) is not { } person)
            {
                return Results.Challenge(new AuthenticationProperties { RedirectUri = http.Request.Path }, [CookieAuthenticationDefaults.AuthenticationScheme]);
            }

            var joined = await invitations.JoinAsync(invite, me, ct);
            if (!joined.IsSuccess)
            {
                return Page("Can't join", joined.Refusal!.Message, StatusCodes.Status403Forbidden);
            }

            // Sign in again so the cookie carries the role.
            await SignInEndpoints.SignInPersonAsync(http, person, joined.Value);
            return Results.Redirect("/?joined=1");
        });

        return app;
    }

    private static IResult Page(string title, string message, int status) =>
        Results.Content(
            $"<!doctype html><html lang=en><meta name=viewport content='width=device-width, initial-scale=1'><title>{WebUtility.HtmlEncode(title)}</title>" +
            $"<link rel=stylesheet href='/_content/Web/app.css'><main><h1>{WebUtility.HtmlEncode(title)}</h1><p>{WebUtility.HtmlEncode(message)}</p></main>",
            "text/html", statusCode: status);
}
