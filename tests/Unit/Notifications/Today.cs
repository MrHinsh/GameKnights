namespace GameKnights.Tests.Unit.Notifications;

/// <summary>
/// #114 SC-004a: the My messages list as the page showed it before the change (Channels.razor's own text, for the
/// club schedule 720,300,60 on voting): the expected values the page, the API and the MCP tools must still give.
/// </summary>
internal static class Today
{
    public static readonly string[] Kinds =
        ["NominationsOpen", "VotingOpen", "VotingClosesSoon", "VotingClosesSoon2", "VotingClosesSoon3", "PlaceOnNight", "TablesPublished", "SeatChanged", "NightCancelled", "NightMoved", "RoleChanged", "NameClaimed"];

    public static readonly string?[] When =
        ["When it opens", "When it opens", "12 hours before the close", "5 hours before the close", "1 hour before the close",
         "When it happens", "When an organiser publishes", "When it happens", "When it happens", "When it happens", "When it happens", "When it happens"];

    public static readonly string?[] Help =
        ["When the Host call opens and hosts can put games forward", "When sign-up and picks open", "Only where voting's close is scheduled", null, null,
         "When you're on the Reserves List and a place comes free.", "Which table you're at, with a link to the tables", "If an organiser moves you after the tables are out", "If a night you're coming to is cancelled",
         "If a night you're coming to moves to another date", "If you become an organiser or step down", "Organisers: when a member says which name on the list is theirs"];
}
