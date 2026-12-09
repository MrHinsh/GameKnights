using GameKnights.Api.Screens;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>
/// contracts/http-api.md "Open link (no account)": the club's link (an open link or the invite link) as
/// the full attendee system. The routes without a night act on the link's own night; the routes under
/// /nights/{nightId} act on any upcoming night.
/// </summary>
public static class OpenLinkEndpoints
{
    public sealed record RegisterBody(string? Name, Guid? PersonId);

    public sealed record NameBody(string Name);

    public sealed record NominateBody(int BggId, bool Preferred, int? MinPlayers, int? MaxPlayers);

    public static IEndpointRouteBuilder MapOpenLinkEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/n/{link}").WithTags("Open link").DisableAntiforgery();

        g.MapGet("/", async (string link, OpenLinkScreen s, CancellationToken ct) => Http.From(await s.GetAsync(link, ct)));

        g.MapPost("/registrations", async (string link, RegisterBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(body.PersonId is { } id
                ? await s.RegisterExistingAsync(link, id, ct)
                : await s.RegisterNewNameAsync(link, body.Name ?? "", ct)));

        g.MapDelete("/registrations/{personId:guid}", async (string link, Guid personId, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawAsync(link, personId, ct)));

        g.MapGet("/ballots/{personId:guid}", async (string link, Guid personId, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.GetBallotAsync(link, personId, ct)));

        g.MapPut("/ballots/{personId:guid}", async (string link, Guid personId, BallotInput body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SaveBallotAsync(link, personId, body, ct)));

        // Every upcoming night, and joining as a name-only member (the invite link needs no sign-in).
        g.MapGet("/nights", async (string link, OpenLinkScreen s, CancellationToken ct) => Http.From(await s.GetNightsAsync(link, ct)));

        g.MapPost("/people", async (string link, NameBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.AddNameAsync(link, body.Name ?? "", ct)));

        g.MapGet("/games/search", async (string link, string q, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SearchGamesAsync(link, q, ct)));

        var n = g.MapGroup("/nights/{nightId:guid}");

        n.MapGet("/", async (string link, Guid nightId, OpenLinkScreen s, CancellationToken ct) => Http.From(await s.GetAsync(link, nightId, ct)));

        n.MapPost("/registrations", async (string link, Guid nightId, RegisterBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(body.PersonId is { } id
                ? await s.RegisterExistingAsync(link, nightId, id, ct)
                : await s.RegisterNewNameAsync(link, nightId, body.Name ?? "", ct)));

        n.MapDelete("/registrations/{personId:guid}", async (string link, Guid nightId, Guid personId, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawAsync(link, nightId, personId, ct)));

        n.MapGet("/ballots/{personId:guid}", async (string link, Guid nightId, Guid personId, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.GetBallotAsync(link, nightId, personId, ct)));

        n.MapPut("/ballots/{personId:guid}", async (string link, Guid nightId, Guid personId, BallotInput body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SaveBallotAsync(link, nightId, personId, body, ct)));

        n.MapGet("/host-call/{personId:guid}", async (string link, Guid nightId, Guid personId, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.GetHostCallAsync(link, nightId, personId, ct)));

        n.MapPost("/host-call/{personId:guid}/nominations", async (string link, Guid nightId, Guid personId, NominateBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.NominateAsync(link, nightId, personId, body.BggId, body.Preferred, body.MinPlayers, body.MaxPlayers, ct)));

        n.MapDelete("/host-call/{personId:guid}/nominations/{nid:guid}", async (string link, Guid nightId, Guid personId, Guid nid, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawNominationAsync(link, nightId, personId, nid, ct)));

        n.MapPost("/host-call/{personId:guid}/nominations/{nid:guid}/preferred", async (string link, Guid nightId, Guid personId, Guid nid, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.MarkPreferredAsync(link, nightId, personId, nid, ct)));

        n.MapPut("/host-call/{personId:guid}/nominations/{nid:guid}/players", async (string link, Guid nightId, Guid personId, Guid nid, NominationEndpoints.PlayersBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SetPlayersAsync(link, nightId, personId, nid, body.MinPlayers, body.MaxPlayers, ct)));

        n.MapPost("/host-call/{personId:guid}/nominations/{nid:guid}/expansions", async (string link, Guid nightId, Guid personId, Guid nid, NominationEndpoints.ExpansionBody body, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.AddExpansionAsync(link, nightId, personId, nid, body.BggId, body.Name, ct)));

        n.MapDelete("/host-call/{personId:guid}/nominations/{nid:guid}/expansions", async (string link, Guid nightId, Guid personId, Guid nid, string name, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.RemoveExpansionAsync(link, nightId, personId, nid, name, ct)));

        return app;
    }
}
