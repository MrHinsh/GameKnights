using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Seating.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Seating.Mcp;

/// <summary>
/// Placement rules for an AI assistant (FR-043 to FR-046a): which rules apply to seating and in what order,
/// their settings, Keep-apart pairs and newcomer marks. Organisers only; every change is audited.
/// </summary>
[McpServerToolType]
public sealed class PlacementRuleTools
{
    [McpServerTool(Name = "get_placement_rules", ReadOnly = true)]
    [Description("The policies (placement rules) in the order they apply, each with the feature it belongs to (Keep-apart pairs, Newcomers or Teaching): each policy's name, whether it is hard (never broken by table building) or soft (a preference), on or off, its settings, and whether it is built. Only policies for features the club has set up are listed, and any that is on. With gameNightId, that night's policies: its own, else the ones it took when it opened. Also lists Keep-apart pairs and the people marked new. Organisers only.")]
    public static async Task<PlacementRulesView> GetPlacementRules(
        IClubApi api, [Description("Optional: a night's gameNightId for that night's rules.")] Guid? gameNightId, CancellationToken ct) =>
        Answer.From(await api.GetPlacementRulesAsync(gameNightId, PlacementRulesParts.All, ct));

    [McpServerTool(Name = "set_placement_rules", Idempotent = true)]
    [Description("Turn policies (placement rules) on or off and set their order (earlier applies first and weighs more). Give every policy you want listed, by name from get_placement_rules. With gameNightId, changes that night only. Organisers only.")]
    public static async Task<PlacementRulesView> SetPlacementRules(
        IClubApi api,
        [Description("Rule names that are on, in order.")] string[] on,
        [Description("Rule names that are off.")] string[]? off,
        [Description("Optional: a night's gameNightId to change that night only.")] Guid? gameNightId,
        CancellationToken ct) =>
        Answer.From(await api.SetPlacementRulesAsync(
            [.. on.Select(n => new PlacementRuleChoice(n, true)), .. (off ?? []).Select(n => new PlacementRuleChoice(n, false))], gameNightId, PlacementRulesParts.All, ct));

    [McpServerTool(Name = "clear_night_placement_rules", Idempotent = true)]
    [Description("A night goes back to its series' or the club's policies as they are now. Organisers only.")]
    public static async Task<PlacementRulesView> ClearNightPlacementRules(IClubApi api, Guid gameNightId, CancellationToken ct) =>
        Answer.From(await api.ClearNightPlacementRulesAsync(gameNightId, PlacementRulesParts.All, ct));

    [McpServerTool(Name = "set_placement_rule_settings", Idempotent = true)]
    [Description("Change one policy's settings, as JSON. NewcomersOffHeavyGames takes {\"weightLimit\": 3.0}, a weight from 1 to 5. Organisers only.")]
    public static async Task<PlacementRulesView> SetPlacementRuleSettings(
        IClubApi api, [Description("The rule's name.")] string rule, [Description("The settings as JSON.")] string settings, CancellationToken ct) =>
        Answer.From(await api.SetPlacementRuleSettingsAsync(rule, settings, PlacementRulesParts.All, ct));

    [McpServerTool(Name = "get_policies", ReadOnly = true)]
    [Description("The policies at a scope: club (the club's standing policies, in their order), series (a series' policies: its own, else the club's) or night (a night's policies: frozen when it opened, else its series' or the club's). Each has its name, feature, hard or soft, on or off and settings; for a series or night also parentOn and parentSettings, what it would take from its series or the club, so a changed one shows. A series' come with its seriesName, a night's with its nightDate. Only policies for features the club has set up are listed, and any that is on. Organisers only.")]
    public static async Task<PlacementRulesView> GetPolicies(
        IClubApi api,
        [Description("club, series or night.")] string scope,
        [Description("The series id (scope series) or gameNightId (scope night); empty for club.")] Guid? id,
        CancellationToken ct) =>
        Answer.From(await api.GetPoliciesAsync(scope, id, PlacementRulesParts.All, ct));

    [McpServerTool(Name = "set_policies", Idempotent = true)]
    [Description("Turn policies on or off and change their settings at a scope: club (also sets their order: earlier applies first and weighs more), series or night (these keep the club's order; a night's change applies even after it opened). Give every policy you want listed, by name from get_policies. Organisers only.")]
    public static async Task<PlacementRulesView> SetPolicies(
        IClubApi api,
        [Description("club, series or night.")] string scope,
        [Description("The series id (scope series) or gameNightId (scope night); empty for club.")] Guid? id,
        [Description("Policy names that are on, in order.")] string[] on,
        [Description("Policy names that are off.")] string[]? off,
        [Description("Optional, series or night only: settings by policy name as JSON, for example {\"NewcomersOffHeavyGames\": {\"weightLimit\": 2.5}}; the weight limit is from 1 to 5.")] string? settings,
        CancellationToken ct)
    {
        System.Text.Json.JsonElement? own = string.IsNullOrWhiteSpace(settings) ? null : System.Text.Json.JsonDocument.Parse(settings).RootElement;
        string? For(string name) => own is { } o && o.TryGetProperty(name, out var v) ? v.GetRawText() : null;
        return Answer.From(await api.SetPoliciesAsync(scope, id,
            [.. on.Select(n => new PlacementRuleChoice(n, true, For(n))), .. (off ?? []).Select(n => new PlacementRuleChoice(n, false, For(n)))], PlacementRulesParts.All, ct));
    }

    [McpServerTool(Name = "add_keep_apart_pair")]
    [Description("Keep two people from ever being seated at the same table by table building. Private to organisers. Organisers only.")]
    public static async Task<PlacementRulesView> AddKeepApartPair(IClubApi api, Guid personA, Guid personB, CancellationToken ct) =>
        Answer.From(await api.AddKeepApartPairAsync(personA, personB, PlacementRulesParts.All, ct));

    [McpServerTool(Name = "remove_keep_apart_pair", Destructive = true)]
    [Description("Stop keeping a pair apart, by the pair's id from get_placement_rules. Organisers only.")]
    public static async Task<PlacementRulesView> RemoveKeepApartPair(IClubApi api, Guid pairId, CancellationToken ct) =>
        Answer.From(await api.RemoveKeepApartPairAsync(pairId, PlacementRulesParts.All, ct));

    [McpServerTool(Name = "mark_newcomer", Idempotent = true)]
    [Description("Mark someone as new to the club, or not. Everyone is new for their first game nights (newcomerNights in get_club_defaults); this mark overrides that either way, for example for a returning member flagged by mistake. Newcomers show on Build tables and Members (isNew in list_members), and the newcomer policies use them. Organisers only.")]
    public static async Task<PlacementRulesView> MarkNewcomer(IClubApi api, Guid personId, bool isNew, CancellationToken ct) =>
        Answer.From(await api.SetNewcomerAsync(personId, isNew, PlacementRulesParts.All, ct));
}
