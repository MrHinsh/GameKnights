using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.GameNights.Mcp;

/// <summary>Game nights for an AI assistant: the upcoming nights, and coming to one or not.</summary>
[McpServerToolType]
public sealed class NightTools
{
    /// <summary>One upcoming night as an assistant reads it.</summary>
    public sealed record NightSummary(
        Guid GameNightId, DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue,
        int? Capacity, int Registered, bool YouAreComing, bool HostCallOpen, bool VotingOpen, bool TablesPublished,
        string? Name, string? Phase, string? PhaseState, DateTimeOffset? PhaseClosesAt, DateTimeOffset? OpensAt, bool YouAreHosting, bool Cancelled);

    public sealed record UpcomingNights(string ClubName, IReadOnlyList<NightSummary> Nights);

    [McpServerTool(Name = "list_upcoming_nights", ReadOnly = true, Idempotent = true)]
    [Description("Every upcoming game night of the club, soonest first: date, times, venue, places taken, whether you are coming or hosting, the one-off's name, and its phase with when it closes (host call for nominating games, voting for picks, tables published), or when it opens if not open yet. Use a night's gameNightId with the other tools.")]
    public static async Task<UpcomingNights> ListUpcomingNights(IClubApi api, CancellationToken ct)
    {
        var view = Answer.From(await api.GetMyNightsAsync(ct));
        return new UpcomingNights(view.ClubName, view.Nights.Select(n => Summary(n, view.SignedInAs)).ToList());
    }

    [McpServerTool(Name = "get_night", ReadOnly = true, Idempotent = true)]
    [Description("One game night in full: the games offered with their hosts (and BGG mechanisms and description), who is coming with their picks (each by their \"Your name\"; you first, hosts marked Hosting, a host's untouched picks marked PicksAreDefault), the most games you may rank, the tables once published, and on a full night the Reserves List in order (reserves), whether you are on it (isReserve) and whether you can join it (canJoinReserves).")]
    public static async Task<OpenLinkView> GetNight(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        [Description("Optional: only the people whose name, or one of whose picks, contains this text.")] string? peopleSearch = null,
        CancellationToken ct = default)
    {
        var night = Answer.From(await api.GetMyNightAsync(gameNightId, ct));
        var text = peopleSearch?.Trim() ?? "";
        string Name(Guid g) => night.OfferedGames.FirstOrDefault(o => o.Game.Id == g)?.Game.Name ?? "";
        return night with
        {
            // The same order as the game night page (FR-018): you first, then by name.
            Participants = night.Participants
                .Where(p => text.Length == 0
                    || p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                    || p.Picks.Any(g => Name(g).Contains(text, StringComparison.CurrentCultureIgnoreCase)))
                .OrderByDescending(p => p.Id == night.SignedInAs)
                .ThenBy(p => p.Name, StringComparer.CurrentCulture)
                .ToList(),
        };
    }

    [McpServerTool(Name = "register_for_night", Idempotent = true)]
    [Description("Say you are coming to a game night (registers you, the signed-in person, only). Open in the host call, while voting is open and after voting closes; a late sign-up comes with no picks and is fitted in at table building. Refused with night-full when the club set a limit and it is reached: use join_reserves then.")]
    public static async Task<string> RegisterForNight(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        CancellationToken ct)
    {
        var me = Answer.From(await api.RegisterMeAsync(gameNightId, ct));
        return $"{me.Name} is registered for the night {gameNightId}.";
    }

    [McpServerTool(Name = "withdraw_from_night", Destructive = true, Idempotent = true)]
    [Description("Say you are no longer coming to a game night (withdraws you, the signed-in person, only); your picks for that night are dropped with it, and while voting is open the first reserve gets your place at once. On the Reserves List, it takes you off the list. Refused with hosting (409) while you have a game nominated on the night: withdraw your games first, or ask an organiser.")]
    public static async Task<string> WithdrawFromNight(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        CancellationToken ct)
    {
        Answer.From(await api.WithdrawMeAsync(gameNightId, ct));
        return $"You are withdrawn from the night {gameNightId}.";
    }

    [McpServerTool(Name = "join_reserves", Idempotent = false)]
    [Description("Join the end of a full game night's Reserves List (you, the signed-in person): while voting is open, when a place frees up or an organiser raises or removes the limit, the first reserve is signed up at once (after voting closes, reserves stay on the list) and emailed where email is set up. Refused with not-full (the night has room or no limit: use register_for_night), already-registered, already-reserve or night-not-open.")]
    public static async Task<string> JoinReserves(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        CancellationToken ct)
    {
        var me = Answer.From(await api.JoinReservesAsync(gameNightId, ct));
        return $"{me.Name} is on the Reserves List for the night {gameNightId}.";
    }

    private static NightSummary Summary(AttendeeNightView n, Guid? me) => new(
        n.GameNightId, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Capacity, n.Registered,
        me is { } id && n.RegisteredIds.Contains(id), n.HostCallOpen, n.VotingOpen, n.TablesPublished,
        n.Name, n.CurrentPhase?.Kind, n.CurrentPhase?.State, n.CurrentPhase?.ClosesAt, n.OpensAt,
        me is { } host && (n.HostIds?.Contains(host) ?? false), n.Cancelled);
}

/// <summary>The upcoming nights as a read-only resource, for assistants that read context before acting.</summary>
[McpServerResourceType]
public sealed class NightResources
{
    [McpServerResource(UriTemplate = "club://nights/upcoming", Name = "upcoming_nights", MimeType = "application/json")]
    [Description("The club's upcoming game nights and whether you are coming to each (same as list_upcoming_nights).")]
    public static async Task<string> UpcomingNights(IClubApi api, CancellationToken ct) =>
        System.Text.Json.JsonSerializer.Serialize(await NightTools.ListUpcomingNights(api, ct), Json);

    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);
}
