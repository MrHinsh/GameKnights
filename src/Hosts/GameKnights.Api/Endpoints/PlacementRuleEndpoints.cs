using GameKnights.Api.Screens;
using GameKnights.Seating.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace GameKnights.Api.Endpoints;

/// <summary>
/// contracts/http-api.md, Placement rules (FR-043 to FR-046a): the club's rules and one night's, a rule's
/// settings, Keep-apart pairs and newcomer marks. Organisers only; every change audited.
/// </summary>
public static class PlacementRuleEndpoints
{
    /// <summary>What every read and change here can be asked to give with the rules; left out unless asked for.</summary>
    public sealed record PartsQuery(
        [FromQuery(Name = "includePairs")] bool? IncludePairs,
        [FromQuery(Name = "includePeople")] bool? IncludePeople,
        [FromQuery(Name = "includeNewcomers")] bool? IncludeNewcomers)
    {
        public PlacementRulesParts Parts => new(IncludePairs == true, IncludePeople == true, IncludeNewcomers == true);
    }

    public static IEndpointRouteBuilder MapPlacementRuleEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api").WithTags("Organisers");
        g.MapGet("/seating/placement-rules", async ([AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetAsync(null, q.Parts, ct)));
        g.MapPut("/seating/placement-rules", async (PlacementRulesInput input, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.ChooseAsync(null, input, q.Parts, ct)));
        g.MapPut("/seating/placement-rules/{rule}/settings", async (string rule, HttpRequest req, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) =>
        {
            using var reader = new StreamReader(req.Body);
            return Http.From(await s.SetSettingsAsync(rule, await reader.ReadToEndAsync(ct), q.Parts, ct));
        });
        // This address is the pairs' own, so they are always given.
        g.MapGet("/seating/placement-rules/KeepApart/pairs", async ([AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetAsync(null, q.Parts with { IncludePairs = true }, ct)));
        g.MapPost("/seating/placement-rules/KeepApart/pairs", async (KeepApartPairInput input, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.AddPairAsync(input, q.Parts, ct)));
        g.MapDelete("/seating/placement-rules/KeepApart/pairs/{pairId:guid}", async (Guid pairId, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.RemovePairAsync(pairId, q.Parts, ct)));
        g.MapGet("/game-nights/{id:guid}/seating/placement-rules", async (Guid id, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetAsync(id, q.Parts, ct)));
        g.MapPut("/game-nights/{id:guid}/seating/placement-rules", async (Guid id, PlacementRulesInput input, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.ChooseAsync(id, input, q.Parts, ct)));
        g.MapDelete("/game-nights/{id:guid}/seating/placement-rules", async (Guid id, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.ClearNightAsync(id, q.Parts, ct)));
        g.MapGet("/series/{id:guid}/policies", async (Guid id, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetPoliciesAsync("series", id, q.Parts, ct)));
        g.MapPut("/series/{id:guid}/policies", async (Guid id, PlacementRulesInput input, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.SetPoliciesAsync("series", id, input, q.Parts, ct)));
        g.MapGet("/game-nights/{id:guid}/policies", async (Guid id, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.GetPoliciesAsync("night", id, q.Parts, ct)));
        g.MapPut("/game-nights/{id:guid}/policies", async (Guid id, PlacementRulesInput input, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.SetPoliciesAsync("night", id, input, q.Parts, ct)));
        g.MapPut("/members/{personId:guid}/new", async (Guid personId, NewcomerInput input, [AsParameters] PartsQuery q, PlacementRulesScreen s, CancellationToken ct) => Http.From(await s.SetNewcomerAsync(personId, input.IsNew, q.Parts, ct)));
        // The page's old address (before it was named Policies in pages.md) goes to Policies, so old links and bookmarks still work.
        app.MapGet("/organiser/placement-rules", () => Results.Redirect("/organiser/policies", permanent: true)).ExcludeFromDescription();
        return app;
    }
}
