using GameKnights.Api.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, Exports: a night on paper (FR-030), as data for the print view and as CSV downloads.</summary>
public static class ExportEndpoints
{
    public static IEndpointRouteBuilder MapExportEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/game-nights/{id:guid}/exports").WithTags("Organisers");

        g.MapGet("", async (Guid id, ExportsScreen s, CancellationToken ct) => Http.From(await s.GetAsync(id, ct)));

        g.MapGet("/registrations.csv", async (Guid id, ExportsScreen s, CancellationToken ct) => File(await s.RegistrationsCsvAsync(id, ct)));

        g.MapGet("/tables.csv", async (Guid id, ExportsScreen s, CancellationToken ct) => File(await s.TablesCsvAsync(id, ct)));

        return app;
    }

    /// <summary>A CSV download (UTF-8 with a byte order mark), or the refusal as problem details.</summary>
    private static IResult File(ApiResult<CsvFile> result) =>
        result.Ok
            ? Results.File(Csv.Bytes(result.Value!.Text), "text/csv; charset=utf-8", result.Value.FileName)
            : Http.From(result);
}
