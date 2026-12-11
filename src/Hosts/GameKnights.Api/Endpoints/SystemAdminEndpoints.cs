using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, System admin area: the System admins page (FR-054a, T227); system admins only.</summary>
public static class SystemAdminEndpoints
{
    public static IEndpointRouteBuilder MapSystemAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/system-admins").WithTags("System admins").DisableAntiforgery();

        g.MapGet("", async (SystemAdminsScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));

        g.MapPut("/{personId:guid}", async (Guid personId, SystemAdminsScreen s, CancellationToken ct) => Http.From(await s.AddAsync(personId, ct)));

        g.MapDelete("/{personId:guid}", async (Guid personId, SystemAdminsScreen s, CancellationToken ct) => Http.From(await s.RemoveAsync(personId, ct)));

        return app;
    }
}
