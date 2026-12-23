using GameKnights.Api.Screens;
using GameKnights.Seating.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>
/// contracts/http-api.md, Placement rules (FR-043 to FR-046a): the club's rules and one night's, a rule's
/// settings, Keep-apart pairs and newcomer marks. Organisers only; every change audited.
/// </summary>
public static class PlacementRuleEndpoints
{
    public static IEndpointRouteBuilder MapPlacementRuleEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").WithTags("Organisers");
        g.MapGet("/seating/placement-rules", async (PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetAsync(null, ct)));
        g.MapPut("/seating/placement-rules", async (PlacementRulesInput input, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.ChooseAsync(null, input, ct)));
        g.MapPut("/seating/placement-rules/{rule}/settings", async (string rule, HttpRequest req, PlacementRulesScreen s, CancellationToken ct) =>
        {
            using var reader = new StreamReader(req.Body);
            return Http.From(await s.SetSettingsAsync(rule, await reader.ReadToEndAsync(ct), ct));
        });
        g.MapGet("/seating/placement-rules/KeepApart/pairs", async (PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetAsync(null, ct)));
        g.MapPost("/seating/placement-rules/KeepApart/pairs", async (KeepApartPairInput input, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.AddPairAsync(input, ct)));
        g.MapDelete("/seating/placement-rules/KeepApart/pairs/{pairId:guid}", async (Guid pairId, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.RemovePairAsync(pairId, ct)));
        g.MapGet("/game-nights/{id:guid}/seating/placement-rules", async (Guid id, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetAsync(id, ct)));
        g.MapPut("/game-nights/{id:guid}/seating/placement-rules", async (Guid id, PlacementRulesInput input, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.ChooseAsync(id, input, ct)));
        g.MapDelete("/game-nights/{id:guid}/seating/placement-rules", async (Guid id, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.ClearNightAsync(id, ct)));
        g.MapGet("/series/{id:guid}/policies", async (Guid id, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetPoliciesAsync("series", id, ct)));
        g.MapPut("/series/{id:guid}/policies", async (Guid id, PlacementRulesInput input, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.SetPoliciesAsync("series", id, input, ct)));
        g.MapGet("/game-nights/{id:guid}/policies", async (Guid id, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetPoliciesAsync("night", id, ct)));
        g.MapPut("/game-nights/{id:guid}/policies", async (Guid id, PlacementRulesInput input, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.SetPoliciesAsync("night", id, input, ct)));
        g.MapPut("/members/{personId:guid}/new", async (Guid personId, NewcomerInput input, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.SetNewcomerAsync(personId, input.IsNew, ct)));
        // The page's old address (before it was named Policies in pages.md) goes to Policies, so old links and bookmarks still work.
        app.MapGet("/organiser/placement-rules", () => Results.Redirect("/organiser/policies", permanent: true)).ExcludeFromDescription();
        return app;
    }
}
