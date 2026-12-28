using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// Placement rules (FR-043 to FR-046a): the club's rules and one night's, a rule's settings, Keep-apart
/// pairs and newcomer marks. Organisers only. The pairs, the people to choose from and the newcomers are given
/// with the rules only when asked for (parts).
/// </summary>
public partial interface IClubApi
{
    /// <summary>The club's rules in order; with a night, that night's rules.</summary>
    Task<ApiResult<PlacementRulesView>> GetPlacementRulesAsync(Guid? gameNightId = null, PlacementRulesParts? parts = null, CancellationToken ct = default);
    /// <summary>Turn rules on or off and order them; with a night, for that night only.</summary>
    Task<ApiResult<PlacementRulesView>> SetPlacementRulesAsync(IReadOnlyList<PlacementRuleChoice> rules, Guid? gameNightId = null, PlacementRulesParts? parts = null, CancellationToken ct = default);
    /// <summary>The night goes back to the club's rules.</summary>
    Task<ApiResult<PlacementRulesView>> ClearNightPlacementRulesAsync(Guid gameNightId, PlacementRulesParts? parts = null, CancellationToken ct = default);
    /// <summary>A rule's settings as JSON, for example {"weightLimit":3.5}.</summary>
    Task<ApiResult<PlacementRulesView>> SetPlacementRuleSettingsAsync(string rule, string settingsJson, PlacementRulesParts? parts = null, CancellationToken ct = default);
    /// <summary>The policies at a scope: "club", "series" (id is the series) or "night" (id is the game night).</summary>
    Task<ApiResult<PlacementRulesView>> GetPoliciesAsync(string scope, Guid? id = null, PlacementRulesParts? parts = null, CancellationToken ct = default);
    /// <summary>Turn policies on or off and change their settings at a scope; a series or night keeps the club's order.</summary>
    Task<ApiResult<PlacementRulesView>> SetPoliciesAsync(string scope, Guid? id, IReadOnlyList<PlacementRuleChoice> rules, PlacementRulesParts? parts = null, CancellationToken ct = default);
    Task<ApiResult<PlacementRulesView>> AddKeepApartPairAsync(Guid personA, Guid personB, PlacementRulesParts? parts = null, CancellationToken ct = default);
    Task<ApiResult<PlacementRulesView>> RemoveKeepApartPairAsync(Guid pairId, PlacementRulesParts? parts = null, CancellationToken ct = default);
    /// <summary>Mark or unmark someone as new to the club (FR-022b).</summary>
    Task<ApiResult<PlacementRulesView>> SetNewcomerAsync(Guid personId, bool isNew, PlacementRulesParts? parts = null, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    private static string RulesPath(Guid? night) => night is { } n ? $"api/game-nights/{n}/seating/placement-rules" : "api/seating/placement-rules";

    private Task<ApiResult<PlacementRulesView>> RulesAsync(HttpMethod method, string path, object? body, PlacementRulesParts? parts, CancellationToken ct) =>
        SendAsync<PlacementRulesView>(method, path + Query(
            ("includePairs", Asked(parts?.IncludePairs)), ("includePeople", Asked(parts?.IncludePeople)), ("includeNewcomers", Asked(parts?.IncludeNewcomers))), body, ct);

    /// <summary>A part asked for, as a query value; a part that isn't is left out.</summary>
    private static string? Asked(bool? include) => include == true ? "true" : null;

    public Task<ApiResult<PlacementRulesView>> GetPlacementRulesAsync(Guid? gameNightId = null, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Get, RulesPath(gameNightId), null, parts, ct);

    public Task<ApiResult<PlacementRulesView>> SetPlacementRulesAsync(IReadOnlyList<PlacementRuleChoice> rules, Guid? gameNightId = null, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Put, RulesPath(gameNightId), new PlacementRulesInput(rules), parts, ct);

    public Task<ApiResult<PlacementRulesView>> ClearNightPlacementRulesAsync(Guid gameNightId, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Delete, RulesPath(gameNightId), null, parts, ct);

    public Task<ApiResult<PlacementRulesView>> SetPlacementRuleSettingsAsync(string rule, string settingsJson, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Put, $"api/seating/placement-rules/{Uri.EscapeDataString(rule)}/settings",
            System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(settingsJson) ? "{}" : settingsJson).RootElement, parts, ct);

    private static string PoliciesPath(string scope, Guid? id) => (scope, id) switch
    {
        ("series", { } s) => $"api/series/{s}/policies",
        ("night", { } n) => $"api/game-nights/{n}/policies",
        _ => "api/seating/placement-rules",
    };

    public Task<ApiResult<PlacementRulesView>> GetPoliciesAsync(string scope, Guid? id = null, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Get, PoliciesPath(scope, id), null, parts, ct);

    public Task<ApiResult<PlacementRulesView>> SetPoliciesAsync(string scope, Guid? id, IReadOnlyList<PlacementRuleChoice> rules, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Put, PoliciesPath(scope, id), new PlacementRulesInput(rules), parts, ct);

    public Task<ApiResult<PlacementRulesView>> AddKeepApartPairAsync(Guid personA, Guid personB, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Post, "api/seating/placement-rules/KeepApart/pairs", new KeepApartPairInput(personA, personB), parts, ct);

    public Task<ApiResult<PlacementRulesView>> RemoveKeepApartPairAsync(Guid pairId, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Delete, $"api/seating/placement-rules/KeepApart/pairs/{pairId}", null, parts, ct);

    public Task<ApiResult<PlacementRulesView>> SetNewcomerAsync(Guid personId, bool isNew, PlacementRulesParts? parts = null, CancellationToken ct = default) =>
        RulesAsync(HttpMethod.Put, $"api/members/{personId}/new", new NewcomerInput(isNew), parts, ct);
}
