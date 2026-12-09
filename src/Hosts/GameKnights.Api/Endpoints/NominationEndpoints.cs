using GameKnights.Api.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md "Members": game search and nominations.</summary>
public static class NominationEndpoints
{
    /// <summary>A nomination by BGG id (the game is fetched into the cache if needed).</summary>
    public sealed record NominateBody(int BggId, bool Preferred, int? MinPlayers, int? MaxPlayers);

    /// <summary>The players a nomination runs for (FR-037).</summary>
    public sealed record PlayersBody(int MinPlayers, int MaxPlayers);

    /// <summary>An expansion from BGG's list (BggId) or free text (BggId null).</summary>
    public sealed record ExpansionBody(int? BggId, string Name);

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

        api.MapGet("/host-call", async (HostCallScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));

        api.MapPut("/game-nights/{id:guid}/nominations/{nid:guid}/players", async (Guid id, Guid nid, PlayersBody body, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.SetPlayersAsync(new GameNightId(id), nid, body.MinPlayers, body.MaxPlayers, ct)));

        api.MapPost("/game-nights/{id:guid}/nominations/{nid:guid}/expansions", async (Guid id, Guid nid, ExpansionBody body, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.AddExpansionAsync(new GameNightId(id), nid, body.BggId, body.Name, ct)));

        api.MapDelete("/game-nights/{id:guid}/nominations/{nid:guid}/expansions", async (Guid id, Guid nid, string name, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.RemoveExpansionAsync(new GameNightId(id), nid, name, ct)));

        return app;
    }
}
