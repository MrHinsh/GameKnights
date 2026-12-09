using System.Text.Json;
using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/club-import.md: bring a club data file in, adding only what is missing; organisers only.</summary>
public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        // The import runs apart from this request (ImportRuns): if the caller goes away or times out, it
        // carries on to the end, and GET /api/import/last gives its result.
        app.MapPost("/api/import", async (JsonElement body, bool? dryRun, bool? applyClubSettings, ClubImport import, ImportRuns runs, CancellationToken ct) =>
            {
                if (await import.OrganiserAsync(ct) is not { } organiser)
                {
                    return Http.From(ApiResult<ImportSummaryView>.Fail("organisers-only", "Only organisers can import club data."));
                }

                var run = runs.Start(organiser, ClubImport.Read(body), dryRun ?? false, applyClubSettings ?? false);
                return Http.From(await run.WaitAsync(ct));
            })
            .WithTags("Organisers")
            .DisableAntiforgery();

        app.MapGet("/api/import/last", async (ClubImport import, ImportRuns runs, CancellationToken ct) =>
                await import.OrganiserAsync(ct) is not { } organiser
                    ? Http.From(ApiResult<ImportRunView>.Fail("organisers-only", "Only organisers can import club data."))
                    : runs.Last(organiser) is { } last
                        ? Http.From(ApiResult<ImportRunView>.Success(last))
                        : Http.From(ApiResult<ImportRunView>.Fail("no-import", "No import has run since the site last started.")))
            .WithTags("Organisers");

        return app;
    }
}
