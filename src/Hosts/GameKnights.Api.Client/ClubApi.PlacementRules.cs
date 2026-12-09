using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// Placement rules (FR-043 to FR-046a): the club's rules and one night's, a rule's settings, Keep-apart
/// pairs and newcomer marks. Organisers only.
/// </summary>
public partial interface IClubApi
{
    /// <summary>The club's rules in order; with a night, that night's rules.</summary>
    Task<ApiResult<PlacementRulesView>> GetPlacementRulesAsync(Guid? gameNightId = null, CancellationToken ct = default);
    /// <summary>Turn rules on or off and order them; with a night, for that night only.</summary>
    Task<ApiResult<PlacementRulesView>> SetPlacementRulesAsync(IReadOnlyList<PlacementRuleChoice> rules, Guid? gameNightId = null, CancellationToken ct = default);
    /// <summary>The night goes back to the club's rules.</summary>
    Task<ApiResult<PlacementRulesView>> ClearNightPlacementRulesAsync(Guid gameNightId, CancellationToken ct = default);
    /// <summary>A rule's settings as JSON, for example {"weightLimit":3.5}.</summary>
    Task<ApiResult<PlacementRulesView>> SetPlacementRuleSettingsAsync(string rule, string settingsJson, CancellationToken ct = default);
    Task<ApiResult<PlacementRulesView>> AddKeepApartPairAsync(Guid personA, Guid personB, CancellationToken ct = default);
    Task<ApiResult<PlacementRulesView>> RemoveKeepApartPairAsync(Guid pairId, CancellationToken ct = default);
    /// <summary>Mark or unmark someone as new to the club (FR-022b).</summary>
    Task<ApiResult<PlacementRulesView>> SetNewcomerAsync(Guid personId, bool isNew, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    private static string RulesPath(Guid? night) => night is { } n ? $"api/game-nights/{n}/seating/placement-rules" : "api/seating/placement-rules";

    public Task<ApiResult<PlacementRulesView>> GetPlacementRulesAsync(Guid? gameNightId = null, CancellationToken ct = default) =>
        SendAsync<PlacementRulesView>(HttpMethod.Get, RulesPath(gameNightId), null, ct);

    public Task<ApiResult<PlacementRulesView>> SetPlacementRulesAsync(IReadOnlyList<PlacementRuleChoice> rules, Guid? gameNightId = null, CancellationToken ct = default) =>
        SendAsync<PlacementRulesView>(HttpMethod.Put, RulesPath(gameNightId), new PlacementRulesInput(rules), ct);

    public Task<ApiResult<PlacementRulesView>> ClearNightPlacementRulesAsync(Guid gameNightId, CancellationToken ct = default) =>
        SendAsync<PlacementRulesView>(HttpMethod.Delete, RulesPath(gameNightId), null, ct);

    public Task<ApiResult<PlacementRulesView>> SetPlacementRuleSettingsAsync(string rule, string settingsJson, CancellationToken ct = default) =>
        SendAsync<PlacementRulesView>(HttpMethod.Put, $"api/seating/placement-rules/{Uri.EscapeDataString(rule)}/settings",
            System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(settingsJson) ? "{}" : settingsJson).RootElement, ct);

    public Task<ApiResult<PlacementRulesView>> AddKeepApartPairAsync(Guid personA, Guid personB, CancellationToken ct = default) =>
        SendAsync<PlacementRulesView>(HttpMethod.Post, "api/seating/placement-rules/KeepApart/pairs", new KeepApartPairInput(personA, personB), ct);

    public Task<ApiResult<PlacementRulesView>> RemoveKeepApartPairAsync(Guid pairId, CancellationToken ct = default) =>
        SendAsync<PlacementRulesView>(HttpMethod.Delete, $"api/seating/placement-rules/KeepApart/pairs/{pairId}", null, ct);

    public Task<ApiResult<PlacementRulesView>> SetNewcomerAsync(Guid personId, bool isNew, CancellationToken ct = default) =>
        SendAsync<PlacementRulesView>(HttpMethod.Put, $"api/members/{personId}/new", new NewcomerInput(isNew), ct);
}
