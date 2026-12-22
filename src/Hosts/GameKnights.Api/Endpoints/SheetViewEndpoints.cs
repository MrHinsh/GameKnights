using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;

namespace GameKnights.Api.Endpoints;

/// <summary>Sheet view for Democracy nights (#113, contracts/api.md): the composed sheet in one call.</summary>
public static class SheetViewEndpoints
{
    public static IEndpointRouteBuilder MapSheetViewEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/nights").WithTags("Sheet view").DisableAntiforgery();

        // The caller is the signed-in person or the club-link cookie's name; a visitor may pass the club link (?link=).
        api.MapGet("/{nightId:guid}/sheet", async (Guid nightId, string? link, SheetViewScreen s, CancellationToken ct) =>
            From(await s.GetAsync(nightId, link, ct)));
        return app;
    }

    /// <summary>As Http.From, with "no known person" as 401 (contracts/api.md, sign-in-or-name-required).</summary>
    internal static IResult From<T>(ApiResult<T> result) =>
        result is { Ok: false, Code: SheetViewScreen.SignInOrNameRequired }
            ? Results.Problem(title: result.Message, statusCode: StatusCodes.Status401Unauthorized, extensions: new Dictionary<string, object?> { ["code"] = result.Code })
            : Http.From(result);

    /// <summary>As <see cref="From{T}"/>, but a success is 204 with no body (contracts/api.md: the write-only operations).</summary>
    internal static IResult NoContent<T>(ApiResult<T> result) => result.Ok ? Results.NoContent() : From(result);
}
