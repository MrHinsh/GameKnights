using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md: the signed-in account holder's own journey (Members), used by the MCP server.</summary>
public static class MeEndpoints
{
    public static IEndpointRouteBuilder MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/me").WithTags("Members").DisableAntiforgery();

        api.MapGet("/", async (MeScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));
        // The frame around every page: anyone may ask, and each gets what their role allows.
        api.MapGet("/club", async (MeScreen s, CancellationToken ct) => Http.From(await s.GetClubAsync(ct)));
        api.MapGet("/account", async (MeScreen s, CancellationToken ct) => Http.From(await s.GetAccountAsync(ct)));
        api.MapPut("/account", async (MyAccountChange body, MeScreen s, CancellationToken ct) => Http.From(await s.SaveAccountAsync(body, ct)));
        // #113: how Democracy nights are presented to me; a name-only member is known by the club-link cookie (no person id is sent).
        api.MapGet("/night-presentation", async (NightViewer v, CancellationToken ct) => Http.From(await v.GetMineAsync(ct)));
        api.MapPut("/night-presentation", async (NightPresentationBody body, NightViewer v, CancellationToken ct) => DemocracyNightEndpoints.NoContent(await v.SetMineAsync(body.NightPresentation, ct)));
        api.MapPut("/notifications-email", async (NotificationsEmailChange body, MeScreen s, CancellationToken ct) => Http.From(await s.SetNotificationsEmailAsync(body, ct)));
        // FR-101-6: search, filter (all or coming), page and pageSize, all optional; with none, every night as before.
        api.MapGet("/nights", async (string? search, string? filter, int? page, int? pageSize, MeScreen s, CancellationToken ct) =>
            Http.From(await s.GetNightsAsync(search, filter, page, pageSize, ct)));
        api.MapGet("/nights/next", async (MeScreen s, CancellationToken ct) => Http.From(await s.GetNextNightAsync(ct)));
        // FR-312-2: the offered games' list filters, all optional; with none every offered game comes back. The parts are given only when asked for.
        api.MapGet("/nights/{id:guid}", async (Guid id, int? players, string? playTime, bool? teaching, bool? hidePicked, [AsParameters] NightParts parts, MeScreen s, CancellationToken ct) =>
            Http.From(await s.GetNightAsync(id, new OfferedGameListFilter(players, playTime, teaching, hidePicked), parts, ct)));
        api.MapGet("/nights/{id:guid}/offered-games", async (Guid id, int? players, string? playTime, bool? teaching, bool? hidePicked, string? search, MeScreen s, CancellationToken ct) =>
            Http.From(await s.GetOfferedGamesAsync(id, new OfferedGameListFilter(players, playTime, teaching, hidePicked), search, ct)));
        api.MapGet("/nights/{id:guid}/offered-games/to-pick", async (Guid id, MeScreen s, CancellationToken ct) => Http.From(await s.GetOfferedGamesToPickAsync(id, ct)));
        api.MapPut("/nights/{id:guid}/registration", async (Guid id, MeScreen s, CancellationToken ct) => Http.From(await s.RegisterAsync(id, ct)));
        api.MapDelete("/nights/{id:guid}/registration", async (Guid id, MeScreen s, CancellationToken ct) => Http.From(await s.WithdrawAsync(id, ct)));
        api.MapGet("/nights/{id:guid}/ballot", async (Guid id, bool? includeRemembered, MeScreen s, CancellationToken ct) =>
            Http.From(await s.GetBallotAsync(id, includeRemembered == true, ct)));
        api.MapPut("/nights/{id:guid}/ballot", async (Guid id, BallotInput body, MeScreen s, CancellationToken ct) => Http.From(await s.SaveBallotAsync(id, body, ct)));
        api.MapGet("/nights/{id:guid}/table", async (Guid id, MeScreen s, CancellationToken ct) => Http.From(await s.GetMyTableAsync(id, ct)));
        return app;
    }

    /// <summary>The presentation as text, so an unknown one is refused as presentation-unknown rather than failing to read.</summary>
    public sealed record NightPresentationBody(string? NightPresentation);
}
