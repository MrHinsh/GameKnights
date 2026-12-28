using System.Globalization;
using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md: Past nights (boards 20 v2, 33 and 33b, M111), for members and organisers.</summary>
public static class PastNightsEndpoints
{
    public static IEndpointRouteBuilder MapPastNightsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/past-nights").WithTags("Game nights").DisableAntiforgery();
        group.MapGet("/", async (string? game, string? person, int? page, int? pageSize, string? search, string? filter, int? year, bool? includeYears, PastNightsScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(game, person, page, search, year, ct, pageSize, filter, includeYears == true)));
        group.MapGet("/{date}", async (string date, PastNightsScreen s, CancellationToken ct) =>
            Http.From(DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                ? await s.GetNightAsync(d, ct)
                : ApiResult<PastNightPageView>.Fail("night-not-found", "A past night is opened by its date, as 2026-11-30.")));
        return app;
    }
}
