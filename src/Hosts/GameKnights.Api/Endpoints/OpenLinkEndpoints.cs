using GameKnights.Api.Screens;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md "Open link (no account)".</summary>
public static class OpenLinkEndpoints
{
    public sealed record RegisterBody(string? Name, Guid? PersonId);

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

        return app;
    }
}
