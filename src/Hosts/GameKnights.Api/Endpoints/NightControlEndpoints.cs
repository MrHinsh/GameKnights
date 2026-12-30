using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, Night control: the upcoming nights and each phase's close, open, reopen and extend.</summary>
public static class NightControlEndpoints
{
    public sealed record UntilBody(DateTimeOffset? Until);

    public static IEndpointRouteBuilder MapNightControlEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Scheduling").DisableAntiforgery();

        api.MapGet("/game-nights/current", async (MeScreen s, CancellationToken ct) => Http.From(await s.GetCurrentNightAsync(ct)));

        api.MapGet("/night-control", async (Guid? night, bool? includeTablesPublished, NightControlScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(night, includeTablesPublished == true, ct)));

        api.MapPost("/game-nights/{id:guid}/phases/{kind}/{action:regex(^(close|open|reopen|extend)$)}",
            async (Guid id, string kind, string action, UntilBody? body, bool? includeTablesPublished, NightControlScreen s, CancellationToken ct) =>
                Http.From(await s.ChangeAsync(id, kind, action, body?.Until, includeTablesPublished == true, ct)));

        return app;
    }
}
