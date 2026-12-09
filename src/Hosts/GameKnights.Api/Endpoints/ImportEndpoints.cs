using System.Text.Json;
using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/club-import.md: bring a club data file in, adding only what is missing; organisers only.</summary>
public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/import", async (JsonElement body, bool? dryRun, bool? applyClubSettings, ClubImport import, CancellationToken ct) =>
                Http.From(await import.ImportAsync(ClubImport.Read(body), dryRun ?? false, applyClubSettings ?? false, ct)))
            .WithTags("Organisers")
            .DisableAntiforgery();

        return app;
    }
}