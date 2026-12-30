using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.Selection.Contracts;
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
        string? Name, string? Phase, string? PhaseState, DateTimeOffset? PhaseClosesAt, DateTimeOffset? OpensAt, bool YouAreHosting, bool Cancelled, PhasePurpose? PhasePurpose = null);

    /// <summary>The nights; Total, Page and PageSize only when a search, filter or page was asked for (FR-101-6).</summary>
    public sealed record UpcomingNights(string ClubName, IReadOnlyList<NightSummary> Nights, int? Total = null, int? Page = null, int? PageSize = null);

    [McpServerTool(Name = "list_upcoming_nights", ReadOnly = true, Idempotent = true)]
    [Description("Every upcoming game night of the club, soonest first: date, times, venue, places taken, whether you are coming or hosting, the one-off's name, and its phase (phase, phaseState and phasePurpose: HostCall for nominating games, Voting for picks, whatever the night's mode calls it) with when it closes, or when it opens if not open yet, or that its tables are published. Use a night's gameNightId with the other tools. Optionally search (name, venue or date), filter (all or coming) and page (25 or 50 a page; a page past the end gives the last; total says how many match).")]
    public static async Task<UpcomingNights> ListUpcomingNights(
        IClubApi api,
        [Description("Part of a night's name, venue or date, as December; empty for all.")] string? search = null,
        [Description("all, or coming for the nights you are coming to.")] string? filter = null,
        [Description("The page, from 1.")] int? page = null,
        [Description("Nights per page, 25 or 50; anything else is refused.")] int? pageSize = null,
        CancellationToken ct = default)
    {
        var view = Answer.From(search is null && filter is null && page is null && pageSize is null
            ? await api.GetMyNightsAsync(ct)
            : await api.GetMyNightsAsync(search, filter, page, pageSize, ct));
        return new UpcomingNights(view.ClubName, view.Nights.Select(n => Summary(n, view.SignedInAs)).ToList(), view.Total, view.Page, view.PageSize);
    }

    [McpServerTool(Name = "get_night", ReadOnly = true, Idempotent = true)]
    [Description("One game night in full: the games offered with their hosts (and BGG mechanisms and description; nominations says which of each host's games it is, by its number), who is coming with their picks (each by their \"Your name\"; you first, hosts marked Hosting, a host's untouched picks marked PicksAreDefault; places holds each pick in its own place, an all-zeros id where one is empty; anyGame when they will play any game in place of picks, preferredComplexity how heavy they would like it: Light, Medium or Heavy, null for no preference; ballotUpdatedAt when they last saved their picks, null when they never have), the most games you may rank, picksFillInOrder (how My picks fills places: true, its Pick button puts a game in the next place; false, it has 1st, 2nd and 3rd buttons), its phases, each with its purpose (HostCall or Voting; none when the night's mode doesn't name the phase), the tables once published, and on a full night or while anyone is on it the waiting list in order (waitingList), whether you are on it (callerIsWaiting) and whether you can join it (callerMayWait).")]
    public static async Task<OpenLinkView> GetNight(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        [Description("Optional: only the people whose name, or one of whose picks, contains this text.")] string? peopleSearch = null,
        CancellationToken ct = default)
    {
        var night = Answer.From(await api.GetMyNightAsync(gameNightId, NightParts.All, ct));
        var text = peopleSearch?.Trim() ?? "";
        string Name(Guid g) => night.OfferedGames?.FirstOrDefault(o => o.Game.Id == g)?.Game.Name ?? "";
        return night with
        {
            // The same order as the game night page (FR-018): you first, then by name.
            Participants = night.Participants?
                .Where(p => text.Length == 0
                    || p.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                    || p.Picks.Any(g => Name(g).Contains(text, StringComparison.CurrentCultureIgnoreCase)))
                .OrderByDescending(p => p.Id == night.SignedInAs)
                .ThenBy(p => p.Name, StringComparer.CurrentCulture)
                .ToList(),
        };
    }

    [McpServerTool(Name = "register_for_night", Idempotent = true)]
    [Description("Say you are coming to a game night (registers you, the signed-in person, only). Open in the host call, while voting is open and after voting closes; a late sign-up comes with no picks and is fitted in at table building. Refused with night-full when the club set a limit and it is reached, and when it has room that is kept for the people waiting (they get free places in order while the host call or voting is open; at any other time only an organiser signs anyone up) with already-waiting if you are on its waiting list yourself, else with people-waiting: use wait_for_place then.")]
    public static async Task<string> RegisterForNight(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        CancellationToken ct)
    {
        var me = Answer.From(await api.RegisterMeAsync(gameNightId, ct));
        return $"{me.Name} is registered for the night {gameNightId}.";
    }

    [McpServerTool(Name = "withdraw_from_night", Destructive = true, Idempotent = true)]
    [Description("Say you are no longer coming to a game night (withdraws you, the signed-in person, only); your choices for that night go with you (picks, OK and not-for-me marks, teach answers, any game), so if you register again while voting is open you choose again, and after it closes you come with none; your last marks are still remembered for later nights. While the host call or voting is open the first person waiting gets your place at once. On the waiting list, it takes you off the list. Refused with hosting (409) while you have a game nominated on the night, organisers included: withdraw your games first, or ask an organiser.")]
    public static async Task<string> WithdrawFromNight(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        CancellationToken ct)
    {
        Answer.From(await api.WithdrawMeAsync(gameNightId, ct));
        return $"You are withdrawn from the night {gameNightId}.";
    }

    [McpServerTool(Name = "wait_for_place", Idempotent = false)]
    [Description("Join the end of a full game night's waiting list (you, the signed-in person): while the host call or voting is open, when a place frees up or an organiser raises or removes the limit, the first person waiting is signed up at once and told by email and in the browser, as they chose (set_my_email and set_my_browser_notification, kind PlaceOnNight); someone who gets a place during the host call can nominate a game. At any other time, and so once voting has closed, people waiting stay on the list in order and a freed place is kept for them until the host call or voting opens or reopens, when the first people waiting get the free places at once; someone waiting can't sign themself up for it (register_for_night is refused with already-waiting), only an organiser can. Refused with night-has-room (nobody is on its waiting list and the night has room or no limit: use register_for_night), already-registered, already-waiting or night-not-open.")]
    public static async Task<string> WaitForPlace(
        IClubApi api,
        [Description("The night's gameNightId from list_upcoming_nights.")] Guid gameNightId,
        CancellationToken ct)
    {
        Answer.From(await api.WaitForPlaceAsync(gameNightId, ct: ct));
        return $"You are on the waiting list for the night {gameNightId}.";
    }

    [McpServerTool(Name = "suggest_names", ReadOnly = true, Idempotent = true)]
    [Description("Club names that start like what is typed (a first name or a surname, ignoring case and accents), as the club link's \"Join the club\" field suggests them: at most 5, each with its person id and lastCame, the date of the last night they came to (null if never). Needs at least 2 letters (else the error suggest-too-short); limited to 20 calls a minute (else suggest-rate-limited). People who sign in with an account are not listed.")]
    public static async Task<IReadOnlyList<NameSuggestion>> SuggestNames(
        IClubApi api,
        [Description("The club link's token, the part after /n/ in the club link.")] string link,
        [Description("What has been typed of the name: at least 2 letters.")] string q,
        CancellationToken ct = default) =>
        Answer.From(await api.SuggestNamesAsync(link, q, ct));

    private static NightSummary Summary(AttendeeNightView n, Guid? me) => new(
        n.GameNightId, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Capacity, n.Registered,
        me is { } id && n.RegisteredIds.Contains(id), n.HostCallOpen, n.VotingOpen, n.TablesPublished == true,
        n.Name, n.CurrentPhase?.Kind, n.CurrentPhase?.State, n.CurrentPhase?.ClosesAt, n.OpensAt,
        me is { } host && (n.HostIds?.Contains(host) ?? false), n.Cancelled, n.CurrentPhase?.Purpose);
}

/// <summary>The upcoming nights as a read-only resource, for assistants that read context before acting.</summary>
[McpServerResourceType]
public sealed class NightResources
{
    [McpServerResource(UriTemplate = "club://nights/upcoming", Name = "upcoming_nights", MimeType = "application/json")]
    [Description("The club's upcoming game nights and whether you are coming to each (same as list_upcoming_nights).")]
    public static async Task<string> UpcomingNights(IClubApi api, CancellationToken ct) =>
        System.Text.Json.JsonSerializer.Serialize(await NightTools.ListUpcomingNights(api, ct: ct), Json);

    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);
}
