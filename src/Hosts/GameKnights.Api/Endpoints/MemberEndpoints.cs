using GameKnights.Api.Auth;
using GameKnights.Api.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace GameKnights.Api.Endpoints;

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

        // FR-042: make a member with an account an organiser, or step an organiser down to member.
        api.MapPost("/members/{id:guid}/make-organiser", async (Guid id, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.MakeOrganiserAsync(new PersonId(id), ct)));

        api.MapPost("/members/{id:guid}/step-down", async (Guid id, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.StepDownAsync(new PersonId(id), ct)));

        // The invite landing: no sign-in needed (the link's page joins them by name); ?signin=1 is
        // "Sign in instead": sign in first (the cookie challenge returns here), then join with the account.
        app.MapGet("/join/{invite}", async (string invite, string? signin, HttpContext http, IInvitations invitations, IPeopleQueries people, CancellationToken ct) =>
        {
            if (!invitations.IsInvite(invite))
            {
                return Notice.Show("invite-invalid");
            }

            if (CurrentMember.Read(http.User) is not { } me || await people.GetAsync(me, ct) is not { } person)
            {
                if (signin is "1" or "true")
                {
                    return Results.Challenge(new AuthenticationProperties { RedirectUri = http.Request.Path }, [CookieAuthenticationDefaults.AuthenticationScheme]);
                }

                // No sign-in needed: the link's page asks for a name and joins them as a name-only member,
                // offering "Sign in instead" (docs/design.md, Joining).
                return Results.Redirect("/n/" + Uri.EscapeDataString(invite));
            }

            var joined = await invitations.JoinAsync(invite, me, ct);
            if (!joined.IsSuccess)
            {
                return Notice.Show(joined.Refusal!.Code);
            }

            // Sign in again so the cookie carries the role.
            await SignInEndpoints.SignInPersonAsync(http, person, joined.Value);
            return Results.Redirect("/?joined=1");
        });

        return app;
    }
}
