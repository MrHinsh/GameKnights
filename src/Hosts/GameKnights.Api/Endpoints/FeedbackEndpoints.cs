using GameKnights.Api.Screens;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel.Api;

namespace GameKnights.Api.Endpoints;

/// <summary>Feedback about the app (#113, contracts/api.md): send it, and system administrators read it.</summary>
public static class FeedbackEndpoints
{
    public static IEndpointRouteBuilder MapFeedbackEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Feedback").DisableAntiforgery();
        api.MapPost("/feedback", async (FeedbackRequest body, FeedbackScreen s, CancellationToken ct) => SheetViewEndpoints.NoContent(await s.SendAsync(body, ct)));
        api.MapGet("/system/feedback", async (DateTimeOffset? from, DateTimeOffset? to, FeedbackScreen s, CancellationToken ct) => Http.From(await s.ListAsync(from, to, ct)));
        return app;
    }
}
