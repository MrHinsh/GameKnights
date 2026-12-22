using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;

namespace GameKnights.Api.Endpoints;

/// <summary>The whole of a Democracy night (#113, contracts/api.md) in one read.</summary>
public static class DemocracyNightEndpoints
{
    public static IEndpointRouteBuilder MapDemocracyNightEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/nights").WithTags("Democracy night").DisableAntiforgery();

        // The caller is the signed-in person or the club-link cookie's name; a visitor may pass the club link (?link=).
        api.MapGet("/{nightId:guid}/democracy", async (Guid nightId, string? link, DemocracyNightScreen s, CancellationToken ct) =>
            From(await s.GetAsync(nightId, link, ct)));
        return app;
    }

    /// <summary>As Http.From, with "no known person" as 401 (contracts/api.md, sign-in-or-name-required).</summary>
    internal static IResult From<T>(ApiResult<T> result) =>
        result is { Ok: false, Code: DemocracyNightScreen.SignInOrNameRequired }
            ? Results.Problem(title: result.Message, statusCode: StatusCodes.Status401Unauthorized, extensions: new Dictionary<string, object?> { ["code"] = result.Code })
            : Http.From(result);

    /// <summary>As <see cref="From{T}"/>, but a success is 204 with no body (contracts/api.md: the write-only operations).</summary>
    internal static IResult NoContent<T>(ApiResult<T> result) => result.Ok ? Results.NoContent() : From(result);
}
