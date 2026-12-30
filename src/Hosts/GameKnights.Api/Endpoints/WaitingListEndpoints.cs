using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>The waiting list (#113, docs/specs/game-nights/behaviour.md): join the end of a full night's list.</summary>
public static class WaitingListEndpoints
{
    public static IEndpointRouteBuilder MapWaitingListEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Waiting list").DisableAntiforgery();
        api.MapPut("/nights/{nightId:guid}/wait", async (Guid nightId, string? link, WaitingListScreen s, CancellationToken ct) => DemocracyNightEndpoints.NoContent(await s.WaitAsync(nightId, link, ct)));
        return app;
    }
}
