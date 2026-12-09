using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.Library.Api;

/// <summary>contracts/http-api.md "Members": game search (cached games, then BGG).</summary>
public static class LibraryApi
{
    public static IEndpointRouteBuilder MapLibraryApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Members").DisableAntiforgery();

        api.MapGet("/games/search", async (string q, IFindAGame find, ICurrentMember current, CancellationToken ct) =>
            Http.From(await SearchAsync(find, current, q, ct)));

        return app;
    }

    private static async Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchAsync(IFindAGame find, ICurrentMember current, string query, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is null)
        {
            return ApiResult<IReadOnlyList<GameSearchHitView>>.Fail("members-only", "Sign in as a club member to nominate games.");
        }

        var hits = await find.SearchAsync(query, ct);
        return hits.IsSuccess
            ? ApiResult<IReadOnlyList<GameSearchHitView>>.Success(hits.Value!.Select(h => new GameSearchHitView(h.BggId, h.Name, h.Year)).ToList())
            : ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(hits.Refusal!);
    }
}
