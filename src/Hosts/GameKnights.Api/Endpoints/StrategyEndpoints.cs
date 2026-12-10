using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, Selection mode (M49): every stage strategy by name, its settings and whether it is built; organisers only.</summary>
public static class StrategyEndpoints
{
    public static IEndpointRouteBuilder MapStrategyEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").WithTags("Organisers").DisableAntiforgery();
        g.MapGet("/selection/strategies", async (StrategiesScreen s, CancellationToken ct) => Http.From(await s.ListAsync(ct)));
        return app;
    }
}
