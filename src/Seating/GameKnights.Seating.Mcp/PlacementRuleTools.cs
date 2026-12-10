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
        Answer.From(await api.GetPlacementRulesAsync(gameNightId, ct));

    [McpServerTool(Name = "set_placement_rules", Idempotent = true)]
    [Description("Turn policies (placement rules) on or off and set their order (earlier applies first and weighs more). Give every policy you want listed, by name from get_placement_rules. With gameNightId, changes that night only. Organisers only.")]
    public static async Task<PlacementRulesView> SetPlacementRules(
        IClubApi api,
        [Description("Rule names that are on, in order.")] string[] on,
        [Description("Rule names that are off.")] string[]? off,
        [Description("Optional: a night's gameNightId to change that night only.")] Guid? gameNightId,
        CancellationToken ct) =>
        Answer.From(await api.SetPlacementRulesAsync(
            [.. on.Select(n => new PlacementRuleChoice(n, true)), .. (off ?? []).Select(n => new PlacementRuleChoice(n, false))], gameNightId, ct));

    [McpServerTool(Name = "clear_night_placement_rules", Idempotent = true)]
    [Description("A night goes back to its series' or the club's policies as they are now. Organisers only.")]
    public static async Task<PlacementRulesView> ClearNightPlacementRules(IClubApi api, Guid gameNightId, CancellationToken ct) =>
        Answer.From(await api.ClearNightPlacementRulesAsync(gameNightId, ct));

    [McpServerTool(Name = "set_placement_rule_settings", Idempotent = true)]
    [Description("Change one policy's settings, as JSON. NewcomersOffHeavyGames takes {\"weightLimit\": 3.0}. Organisers only.")]
    public static async Task<PlacementRulesView> SetPlacementRuleSettings(
        IClubApi api, [Description("The rule's name.")] string rule, [Description("The settings as JSON.")] string settings, CancellationToken ct) =>
        Answer.From(await api.SetPlacementRuleSettingsAsync(rule, settings, ct));

    [McpServerTool(Name = "add_keep_apart_pair")]
    [Description("Keep two people from ever being seated at the same table by table building. Private to organisers. Organisers only.")]
    public static async Task<PlacementRulesView> AddKeepApartPair(IClubApi api, Guid personA, Guid personB, CancellationToken ct) =>
        Answer.From(await api.AddKeepApartPairAsync(personA, personB, ct));

    [McpServerTool(Name = "remove_keep_apart_pair", Destructive = true)]
    [Description("Stop keeping a pair apart, by the pair's id from get_placement_rules. Organisers only.")]
    public static async Task<PlacementRulesView> RemoveKeepApartPair(IClubApi api, Guid pairId, CancellationToken ct) =>
        Answer.From(await api.RemoveKeepApartPairAsync(pairId, ct));

    [McpServerTool(Name = "mark_newcomer", Idempotent = true)]
    [Description("Mark someone as new to the club, or not. Everyone is new for their first game nights (newcomerNights in get_club_defaults); this mark overrides that either way, for example for a returning member flagged by mistake. Newcomers show on Build tables and Members (isNew in list_members), and the newcomer policies use them. Organisers only.")]
    public static async Task<PlacementRulesView> MarkNewcomer(IClubApi api, Guid personId, bool isNew, CancellationToken ct) =>
        Answer.From(await api.SetNewcomerAsync(personId, isNew, ct));
}
