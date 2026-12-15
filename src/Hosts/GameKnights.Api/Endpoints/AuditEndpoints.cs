using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, Audit trail: who did what, when and how (FR-031), filtered and paged; organisers only.</summary>
public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/audit", async (Guid? night, Guid? person, string? kind, DateOnly? from, DateOnly? to, int? page, int? pageSize, bool? expand, AuditScreen s, CancellationToken ct) =>
                Http.From(await s.GetAsync(new AuditQuery(night, person, kind, from, to, page ?? 1, pageSize ?? 50, expand ?? false), ct)))
            .WithTags("Organisers");

        return app;
    }
}
