using GameKnights.Api.Auth;
using GameKnights.Api.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md: the club link's sign-in landing (Members), and the club link and people (Organisers).</summary>
public static class MemberEndpoints
{
    public sealed record NameBody(string Name);

    public sealed record MergeBody(Guid AccountId);

    public sealed record EmailBody(string Kind, bool On);

    public static IEndpointRouteBuilder MapMemberEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Organisers").DisableAntiforgery();

        api.MapGet("/members", async (MembersScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));

        // The club's one link: organisers see it, and reset it if it leaks (the old link and its cookies stop working).
        api.MapGet("/club-link", async (MembersScreen s, CancellationToken ct) => Http.From(await s.GetClubLinkAsync(ct)));

        // Any signed-in member: the club's current link, so Nights opens it (T228).
        api.MapGet("/me/club-link", async (MembersScreen s, CancellationToken ct) => Http.From(await s.GetMyClubLinkAsync(ct)));

        api.MapPost("/club-link/reset", async (MembersScreen s, CancellationToken ct) => Http.From(await s.ResetClubLinkAsync(ct)));

        api.MapPost("/people/name-only", async (NameBody body, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.AddNameOnlyAsync(body.Name, ct)));

        api.MapPost("/people/{id:guid}/merge", async (Guid id, MergeBody body, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.MergeAsync(new PersonId(id), new PersonId(body.AccountId), ct)));

        // FR-042: make a member with an account an organiser, or step an organiser down to member.
        api.MapPost("/members/{id:guid}/make-organiser", async (Guid id, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.MakeOrganiserAsync(new PersonId(id), ct)));

        api.MapPost("/members/{id:guid}/step-down", async (Guid id, MembersScreen s, CancellationToken ct) =>
            Http.From(await s.StepDownAsync(new PersonId(id), ct)));

        // FR-027a: an organiser changes a member's display name and emails for them, audited.
        api.MapGet("/members/{id:guid}/settings", async (Guid id, MemberSettingsScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(new PersonId(id), ct)));

        api.MapPut("/members/{id:guid}/name", async (Guid id, NameBody body, MemberSettingsScreen s, CancellationToken ct) =>
            Http.From(await s.RenameAsync(new PersonId(id), body.Name, ct)));

        api.MapPut("/members/{id:guid}/emails", async (Guid id, EmailBody body, MemberSettingsScreen s, CancellationToken ct) =>
            Http.From(await s.SetEmailAsync(new PersonId(id), body.Kind, body.On, ct)));

        // "Sign in instead" from the club link: no sign-in needed to use the link (its page joins them by
        // name); ?signin=1 signs in first (the cookie challenge returns here), then joins with the account.
        app.MapGet("/join/{link}", async (string link, string? signin, HttpContext http, IClubLink clubLink, IPeopleQueries people, CancellationToken ct) =>
        {
            if (!await clubLink.IsCurrentAsync(link, ct))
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
                return Results.Redirect("/n/" + Uri.EscapeDataString(link));
            }

            var joined = await clubLink.JoinAsync(link, me, ct);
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
