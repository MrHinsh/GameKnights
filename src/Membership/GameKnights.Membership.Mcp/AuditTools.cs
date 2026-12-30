using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>The audit trail (FR-031) for an AI assistant: who did what, when and how.</summary>
[McpServerToolType]
public sealed class AuditTools
{
    [McpServerTool(Name = "get_audit_log", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: the club's audit trail, newest first: who did what, when and through which channel (SignedIn, OpenLink for the club link, Proxy for an organiser acting for someone, System for the app), and where the change came from (a screen, the API, an AI assistant, the app, or not recorded for older entries). Keep-apart entries are restricted: their details only with expand. Every filter is optional. The answer also lists the kinds recorded, the upcoming nights and the people, with ids to filter by. Refused for anyone who is not an organiser.")]
    public static async Task<AuditView> GetAuditLog(
        IClubApi api,
        [Description("Only entries about this game night (its id from list_upcoming_nights or get_night_control).")] Guid? gameNightId = null,
        [Description("Only entries by or about this person (their personId from list_members or this tool's people list).")] Guid? personId = null,
        [Description("Only this kind of action, for example VotesChanged or RoleChanged (the kinds are listed in the answer).")] string? kind = null,
        [Description("From this date, in the club's local time (yyyy-MM-dd), included.")] DateOnly? from = null,
        [Description("Up to this date, in the club's local time (yyyy-MM-dd), included.")] DateOnly? to = null,
        [Description("The page, from 1; a page past the end gives the last page.")] int? page = null,
        [Description("Entries per page, 25 or 50; anything else is refused. Leave out for the first 50.")] int? pageSize = null,
        [Description("Show the details of restricted entries (Keep-apart pairs); only when the organiser asks for them.")] bool expand = false,
        [Description("Only entries whose who, kind or change contains these words.")] string? search = null,
        [Description("Only this kind, as the page's kind chips (one of the kinds listed in the answer).")] string? filter = null,
        CancellationToken ct = default) =>
        Answer.From(await api.GetAuditLogAsync(new AuditQuery(gameNightId, personId, kind, from, to, page, pageSize, expand, search, filter, IncludeChoices: true), ct));
}
