using GameKnights.Api.Screens;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel.Api;

namespace GameKnights.Api.Endpoints;

/// <summary>Feedback about the app (#113, contracts/api.md): send it, and system administrators read it.</summary>
public static class AppFeedbackEndpoints
{
    public static IEndpointRouteBuilder MapAppFeedbackEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("App feedback").DisableAntiforgery();
        api.MapPost("/app-feedback", async (AppFeedbackRequest body, AppFeedbackScreen s, CancellationToken ct) => DemocracyNightEndpoints.NoContent(await s.GiveAsync(body, ct)));
        api.MapGet("/app-feedback", async (DateTimeOffset? from, DateTimeOffset? to, AppFeedbackScreen s, CancellationToken ct) => Http.From(await s.ListAsync(from, to, ct)));
        return app;
    }
}
