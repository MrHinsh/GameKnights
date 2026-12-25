using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md: claiming a name (FR-006a, T234): the member's one-time step, and the organisers' line, Undo and Dismiss.</summary>
public static class ClaimNameEndpoints
{
    public static IEndpointRouteBuilder MapClaimNameEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();

        api.MapGet("/me/claim-name", async (string? q, string? link, ClaimNameScreen s, CancellationToken ct) => Http.From(await s.GetStepAsync(ct, q, link))).WithTags("Members");
        api.MapPost("/me/claim-name", async (ClaimNameInput body, string? link, ClaimNameScreen s, CancellationToken ct) => Http.From(await s.ClaimAsync(body, ct, link))).WithTags("Members");
        api.MapGet("/members/claims", async (ClaimNameScreen s, CancellationToken ct) => Http.From(await s.GetNoticesAsync(ct))).WithTags("Organisers");
        api.MapDelete("/members/{id:guid}/claim-notice", async (Guid id, ClaimNameScreen s, CancellationToken ct) => Http.From(await s.DismissAsync(id, ct))).WithTags("Organisers");
        api.MapPost("/members/{id:guid}/undo-merge", async (Guid id, ClaimNameScreen s, CancellationToken ct) => Http.From(await s.UndoAsync(id, ct))).WithTags("Organisers");
        return app;
    }
}
