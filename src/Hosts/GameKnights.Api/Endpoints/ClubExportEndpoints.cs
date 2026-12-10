using System.Text;
using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, System admin area: the club export (FR-053, T194); system admins only.</summary>
public static class ClubExportEndpoints
{
    public static IEndpointRouteBuilder MapClubExportEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/export").WithTags("System admins");

        g.MapGet("", async (ClubExportScreen s, CancellationToken ct) => Http.From(await s.GetSummaryAsync(ct)));

        g.MapGet("/club.json", async (ClubExportScreen s, CancellationToken ct) =>
        {
            var r = await s.ExportAsync(ct);
            return r.Ok
                ? Results.File(Encoding.UTF8.GetBytes(r.Value.Json), "application/json; charset=utf-8", r.Value.FileName)
                : Http.From(ApiResult<ClubExportSummaryView>.Fail(r.Code!, r.Message!));
        });

        return app;
    }
}
