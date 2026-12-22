using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>The Reserves List (#113, contracts/api.md): join the end of a full night's list.</summary>
public static class ReserveEndpoints
{
    public static IEndpointRouteBuilder MapReserveEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Reserves").DisableAntiforgery();
        api.MapPost("/nights/{nightId:guid}/reserves", async (Guid nightId, ReservesScreen s, CancellationToken ct) => SheetViewEndpoints.NoContent(await s.JoinAsync(nightId, ct)));
        return app;
    }
}
