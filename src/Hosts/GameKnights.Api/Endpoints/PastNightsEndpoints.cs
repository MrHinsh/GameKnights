using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md: Past nights (board 20, M111), for members and organisers.</summary>
public static class PastNightsEndpoints
{
    public static IEndpointRouteBuilder MapPastNightsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/api/past-nights").WithTags("Game nights").DisableAntiforgery()
            .MapGet("/", async (string? game, string? person, int? page, PastNightsScreen s, CancellationToken ct) =>
                Http.From(await s.GetAsync(game, person, page ?? 1, ct)));
        return app;
    }
}
