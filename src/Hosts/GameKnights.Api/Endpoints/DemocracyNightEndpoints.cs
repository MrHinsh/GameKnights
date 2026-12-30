using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;

namespace GameKnights.Api.Endpoints;

/// <summary>The whole of a Democracy night (#113, docs/specs/selection/behaviour.md) in one read.</summary>
public static class DemocracyNightEndpoints
{
    public static IEndpointRouteBuilder MapDemocracyNightEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/nights").WithTags("Democracy night").DisableAntiforgery();

        // The caller is the signed-in person or the club-link cookie's name; a visitor may pass the club link (?link=).
        api.MapGet("/{nightId:guid}/democracy", async (Guid nightId, string? link, bool? includeRefusals, bool? includeNightPresentation, DemocracyNightScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(nightId, link, includeRefusals == true, includeNightPresentation == true, ct)));
        return app;
    }

    /// <summary>As Http.From, but a success is 204 with no body (the write-only operations: the caller reads the night again).</summary>
    internal static IResult NoContent<T>(ApiResult<T> result) => result.Ok ? Results.NoContent() : Http.From(result);
}
