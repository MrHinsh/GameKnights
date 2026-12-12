using System.Text.Json;
using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/club-import.md: bring a club data file in (members, BGG usernames, games, series, past nights with their tables, nominations and ballots, one-offs and this week), adding only what is missing; system admins only (T193).</summary>
public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        // The import runs apart from this request (ImportRuns): if the caller goes away or times out, it
        // carries on to the end, and GET /api/import/last gives its result.
        app.MapPost("/api/import", async (JsonElement body, bool? dryRun, ClubImport import, ImportRuns runs, CancellationToken ct) =>
            {
                if (await import.SystemAdminAsync(ct) is not { } organiser)
                {
                    return Http.From(ApiResult<ImportSummaryView>.Fail("not-system-admin", "Only system admins can import club data."));
                }

                var run = runs.Start(organiser, ClubImport.Read(body), dryRun ?? false);
                return Http.From(await run.WaitAsync(ct));
            })
            .WithTags("System admins")
            .DisableAntiforgery();

        app.MapGet("/api/import/last", async (ClubImport import, ImportRuns runs, CancellationToken ct) =>
                await import.SystemAdminAsync(ct) is not { } organiser
                    ? Http.From(ApiResult<ImportRunView>.Fail("not-system-admin", "Only system admins can import club data."))
                    : runs.Last(organiser) is { } last
                        ? Http.From(ApiResult<ImportRunView>.Success(last))
                        : Http.From(ApiResult<ImportRunView>.Fail("no-import", "No import has run since the site last started.")))
            .WithTags("System admins");

        return app;
    }
}
