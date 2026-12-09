using GameKnights.Api.Screens;
using GameKnights.Notifications.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md: the club's own mail account, set up in the app by an organiser, and a test send.</summary>
public static class EmailSetupEndpoints
{
    public static IEndpointRouteBuilder MapEmailSetupEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api/club/email").WithTags("Organisers").DisableAntiforgery();

        api.MapGet("/", async (EmailSetupScreen s, CancellationToken ct) => Http.From(await s.GetAsync(ct)));
        api.MapPut("/", async (EmailSetupChange body, EmailSetupScreen s, CancellationToken ct) => Http.From(await s.SaveAsync(body, ct)));
        api.MapPost("/test", async (EmailSetupScreen s, CancellationToken ct) => Http.From(await s.SendTestAsync(ct)));
        return app;
    }
}
