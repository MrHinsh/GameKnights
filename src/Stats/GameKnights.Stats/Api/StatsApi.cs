using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using GameKnights.Stats.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.Stats.Api;

/// <summary>
/// contracts/http-api.md, Stats (board 34, T249): the club's stats and the signed-in member's own, for a year or all
/// time, as last computed. Members only; "Me" is always the caller's.
/// </summary>
public static class StatsApi
{
    public static IEndpointRouteBuilder MapStatsApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/stats").WithTags("Stats").DisableAntiforgery();

        api.MapGet("/club", async (string? year, IStatsQueries stats, ICurrentMember current, IMembershipQueries membership, CancellationToken ct) =>
            Http.From(await GetAsync(year, current, membership, (_, p) => stats.GetClubAsync(p, ct), ct)));

        api.MapGet("/me", async (string? year, IStatsQueries stats, ICurrentMember current, IMembershipQueries membership, CancellationToken ct) =>
            Http.From(await GetAsync(year, current, membership, (me, p) => stats.GetMineAsync(me, p, ct), ct)));

        api.MapGet("/my-collection", async (string? year, IStatsQueries stats, ICurrentMember current, IMembershipQueries membership, CancellationToken ct) =>
            Http.From(await GetAsync(year, current, membership, (me, p) => stats.GetMyCollectionAsync(me, p, ct), ct)));

        return app;
    }

    private static async Task<ApiResult<T>> GetAsync<T>(
        string? year, ICurrentMember current, IMembershipQueries membership, Func<PersonId, string?, Task<T>> read, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || await membership.GetRoleAsync(me, ct) is null)
        {
            return ApiResult<T>.Fail("members-only", "Stats are for the club's members. Sign in first.");
        }

        if (!StatsPeriod.TryParse(year, out var period))
        {
            return ApiResult<T>.Fail("bad-year", "Give a year, such as 2026, or \"all\" for all time.");
        }

        return ApiResult<T>.Success(await read(me, period));
    }
}
