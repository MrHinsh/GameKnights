using BoardGameClub.App.Screens;
using BoardGameClub.SharedKernel;

namespace BoardGameClub.App.Endpoints;

/// <summary>contracts/http-api.md "Members": game search and nominations.</summary>
public static class NominationEndpoints
{
    /// <summary>A nomination by BGG id (the game is fetched into the cache if needed).</summary>
    public sealed record NominateBody(int BggId, bool Preferred, int? MinPlayers, int? MaxPlayers);

    public static IEndpointRouteBuilder MapNominationEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Members").DisableAntiforgery();

        api.MapGet("/games/search", async (string q, HostCallScreen s, CancellationToken ct) => Http.From(await s.SearchAsync(q, ct)));

        api.MapGet("/game-nights/{id:guid}/host-call", async (Guid id, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(new GameNightId(id), ct)));

        api.MapPost("/game-nights/{id:guid}/nominations", async (Guid id, NominateBody body, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.NominateAsync(new GameNightId(id), body.BggId, body.Preferred, body.MinPlayers, body.MaxPlayers, ct)));

        api.MapDelete("/game-nights/{id:guid}/nominations/{nid:guid}", async (Guid id, Guid nid, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawAsync(new GameNightId(id), nid, ct)));

        api.MapPost("/game-nights/{id:guid}/nominations/{nid:guid}/preferred", async (Guid id, Guid nid, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.MarkPreferredAsync(new GameNightId(id), nid, ct)));

        return app;
    }
}
