using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>What Home shows: anyone may ask, and each gets what their role allows.</summary>
public static class HomeEndpoints
{
    public static IEndpointRouteBuilder MapHomeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/home", async (HomeScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));
        return app;
    }
}
