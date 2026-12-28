using GameKnights.Api.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md: the organiser dashboard and the WhatsApp reminder.</summary>
public static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        api.MapGet("/dashboard", async (bool? includeTablesPublished, DashboardScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(includeTablesPublished == true, ct)));

        api.MapGet("/game-nights/{id:guid}/reminder/whatsapp", async (Guid id, DashboardScreen s, CancellationToken ct) =>
            Http.From(await s.ReminderTextAsync(new GameNightId(id), ct)));

        return app;
    }
}
