using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Api.Screens;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>
/// contracts/http-api.md "Open link (no account)": the club's link (an open link or the invite link) as
/// the full attendee system. There is one club link: every route that acts on a night names it
/// (/nights/{nightId}), and any upcoming night can be named.
/// </summary>
public static class OpenLinkEndpoints
{
    public sealed record RegisterBody(string? Name, Guid? PersonId);

    public sealed record NameBody(string Name);


    public static IEndpointRouteBuilder MapOpenLinkEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/n/{link}").WithTags("Open link").DisableAntiforgery();

        // Every upcoming night, and joining as a name-only member (the invite link needs no sign-in).
        g.MapGet("/nights", async (string link, Guid? you, OpenLinkScreen s, CancellationToken ct) => Http.From(await s.GetNightsAsync(link, you, ct)));

        // Joining with one name field (FR-314-1, FR-101-4): names that start like what is typed, 20 calls a minute per link and caller.
        g.MapGet("/people/suggest", async (string link, string? q, NameSuggestScreen s, CancellationToken ct) => Http.From(await s.SuggestAsync(link, q, ct)))
            .RequireRateLimiting(NameSuggestLimit.Policy);

        g.MapPost("/people", async (string link, NameBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.AddNameAsync(link, body.Name ?? "", ct)));

        g.MapGet("/games/search", async (string link, string q, string[]? gameTypes, string? sort, bool? clubGamesOnly, bool? otherBggGamesOnly, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SearchGamesAsync(link, q, gameTypes, sort, clubGamesOnly ?? false, otherBggGamesOnly ?? false, ct)));

        g.MapGet("/my-name", async (string link, Guid? you, OpenLinkScreen s, CancellationToken ct) => Http.From(await s.GetMyNameAsync(link, you, ct)));

        var n = g.MapGroup("/nights/{nightId:guid}");

        n.MapGet("/tables", async (string link, Guid nightId, Guid? you, OpenLinkScreen s, CancellationToken ct) => Http.From(await s.GetTablesAsync(link, nightId, you, ct)));

        n.MapGet("/", async (string link, Guid nightId, [AsParameters] NightParts parts, string? openAs, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(link, nightId, parts, openAs, ct)));

        n.MapPost("/registrations", async (string link, Guid nightId, RegisterBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(body.PersonId is { } id
                ? await s.RegisterExistingAsync(link, nightId, id, ct)
                : await s.RegisterNewNameAsync(link, nightId, body.Name ?? "", ct)));

        n.MapDelete("/registrations/{personId:guid}", async (string link, Guid nightId, Guid personId, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawAsync(link, nightId, personId, ct)));

        n.MapGet("/ballots/{personId:guid}", async (string link, Guid nightId, Guid personId, bool? includeRemembered, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.GetBallotAsync(link, nightId, personId, includeRemembered == true, ct)));

        n.MapPut("/ballots/{personId:guid}", async (string link, Guid nightId, Guid personId, BallotInput body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SaveBallotAsync(link, nightId, personId, body, ct)));

        n.MapGet("/host-call/{personId:guid}", async (string link, Guid nightId, Guid personId, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.GetHostCallAsync(link, nightId, personId, includePoints == true, ct)));

        n.MapPost("/host-call/{personId:guid}/nominations", async (string link, Guid nightId, Guid personId, NominationEndpoints.NominateBody body, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.NominateAsync(link, nightId, personId, body.Choice, body.Preferred, body.MinPlayers, body.MaxPlayers, body.Number, includePoints == true, ct)));

        // Its host changes a game they added that is not on BGG (FR-012d).
        n.MapPut("/host-call/{personId:guid}/games/{gameId:guid}", async (string link, Guid nightId, Guid personId, Guid gameId, OwnGameInput body, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.EditGameAsync(link, nightId, personId, gameId, body, includePoints == true, ct)));

        n.MapDelete("/host-call/{personId:guid}/nominations/{nid:guid}", async (string link, Guid nightId, Guid personId, Guid nid, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawNominationAsync(link, nightId, personId, nid, includePoints == true, ct)));

        n.MapPost("/host-call/{personId:guid}/nominations/{nid:guid}/preferred", async (string link, Guid nightId, Guid personId, Guid nid, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.MarkPreferredAsync(link, nightId, personId, nid, includePoints == true, ct)));

        n.MapPut("/host-call/{personId:guid}/nominations/{nid:guid}/players", async (string link, Guid nightId, Guid personId, Guid nid, NominationEndpoints.PlayersBody body, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SetPlayersAsync(link, nightId, personId, nid, body.MinPlayers, body.MaxPlayers, includePoints == true, ct)));

        n.MapPost("/host-call/{personId:guid}/nominations/{nid:guid}/expansions", async (string link, Guid nightId, Guid personId, Guid nid, NominationEndpoints.ExpansionBody body, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.AddExpansionAsync(link, nightId, personId, nid, body.BggId, body.Name, includePoints == true, ct)));

        n.MapDelete("/host-call/{personId:guid}/nominations/{nid:guid}/expansions", async (string link, Guid nightId, Guid personId, Guid nid, string name, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.RemoveExpansionAsync(link, nightId, personId, nid, name, includePoints == true, ct)));

        return app;
    }
}
