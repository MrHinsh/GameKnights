using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Membership.Contracts;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>The club's defaults for new nights (FR-008), for an AI assistant. Organisers only.</summary>
[McpServerToolType]
public sealed class ClubDefaultsTools
{
    [McpServerTool(Name = "get_club_defaults", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: the club's defaults for new nights: name, venue, usual night (meetingDay) and start time (startTime), each empty when the club has none and used as the starting day and time for a new series or one-off night, end time, table limit (empty is none), attendee limit (empty is none) and phase schedule (text: each phase's kind, from the selection mode's modePhases, then = and when it opens / closes, as kind=Tue 09:00/Wed 00:00, phases separated by ; and either time left out; empty means every phase closes by hand; an optional third part is up to 3 \"closes soon\" reminders, minutes before a scheduled close, sent by email; none unless set), the selection mode, the table building strategy Build tables opens with (selectionModes and tableBuildingStrategies list the choices; each selection mode has modePhases, its phases in order, each with its kind and its purpose, HostCall or Voting), the points per rank (first, second, third, ok), the club's time zone (timeZone, an IANA id; UTC until the club sets one), and for Democracy nights nightPresentation (whole-night or guided: how a night is presented to every member until they choose for themselves) and offerNightPresentationChoice (whether people are offered the switch between the two on a night). The policies (placement rules) are get_placement_rules.")]
    public static async Task<ClubDefaultsView> GetClubDefaults(IClubApi api, CancellationToken ct) => Answer.From(await api.GetClubDefaultsAsync(ct));

    [McpServerTool(Name = "set_club_defaults", Idempotent = true)]
    [Description("Organisers: save the club's defaults for new nights. Nights already set up keep theirs. Read them with get_club_defaults first and change only what the person asked for. selectionMode and tableBuilding must be names from the lists get_club_defaults gives; points are never negative. meetingDay and startTime are saved as given: leaving them empty clears them. timeZone is an IANA id such as Europe/Dublin; empty keeps it. nightPresentation is whole-night or guided and offerNightPresentationChoice true or false; leaving either out keeps it.")]
    public static async Task<ClubDefaultsView> SetClubDefaults(IClubApi api, ClubDefaultsView defaults, CancellationToken ct) =>
        Answer.From(await api.SaveClubDefaultsAsync(defaults, ct));
}
