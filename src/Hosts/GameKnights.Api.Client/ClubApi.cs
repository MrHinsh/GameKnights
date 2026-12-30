using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// The front ends' only way into the app: the API's operations as one typed interface, implemented
/// over HTTP by <see cref="HttpClubApi"/>.
/// </summary>
public partial interface IClubApi
{
    /// <summary>
    /// Be told when a night changes. <paramref name="onOutOfDate"/>: read it again. <paramref name="onBallotSaved"/>: someone's
    /// ballot, whole, so nothing is read for it; left out by a page that shows no picks. Dispose to stop.
    /// </summary>
    IDisposable WatchNight(Guid gameNightId, Action onOutOfDate, Action<BallotSaved>? onBallotSaved = null);
    // The club link as the full attendee system: every upcoming night, by night id (no account).

    /// <summary>Every upcoming game night the link opens; with <paramref name="you"/>, that person's own name too when it is this browser's remembered name or the signed-in member (no list of names: FR-314-2).</summary>
    Task<ApiResult<AttendeeNightsView>> GetAttendeeNightsAsync(string link, Guid? you = null, CancellationToken ct = default);
    /// <summary>Whether the club link is current (<c>link-invalid</c> when it isn't), and the viewer's own name by the same check as <see cref="GetAttendeeNightsAsync"/>.</summary>
    Task<ApiResult<MyNameView>> GetMyNameAsync(string link, Guid? you = null, CancellationToken ct = default);
    /// <summary>A night's published tables, and the table the viewer is at when <paramref name="you"/> is this browser's remembered name or the signed-in member.</summary>
    Task<ApiResult<NightTablesView>> GetNightTablesAsync(string link, Guid nightId, Guid? you = null, CancellationToken ct = default);
    /// <summary>Club names starting like what is typed, for joining with one name field (FR-314-1): at least 2 letters, at most 5.</summary>
    Task<ApiResult<IReadOnlyList<NameSuggestion>>> SuggestNamesAsync(string link, string typed, CancellationToken ct = default);
    /// <summary>Join through the link as a name-only member (a new name, or an existing one returned as is).</summary>
    Task<ApiResult<PersonView>> JoinByNameAsync(string link, string name, CancellationToken ct = default);
    /// <summary>
    /// One night, with the parts asked for. <paramref name="openAs"/> opens it as the Night page does: "whole-night", "guided" or
    /// "default" (the caller's own choice, else the club's); the answer says which it was.
    /// </summary>
    Task<ApiResult<OpenLinkView>> GetNightAsync(string link, Guid nightId, NightParts? parts = null, string? openAs = null, CancellationToken ct = default);
    Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, Guid nightId, string name, CancellationToken ct = default);
    Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid nightId, Guid personId, CancellationToken ct = default);
    Task<ApiResult<bool>> WithdrawAsync(string link, Guid nightId, Guid personId, CancellationToken ct = default);
    Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid nightId, Guid personId, BallotInput ballot, CancellationToken ct = default);
    /// <summary>
    /// The host call for one night, for the person acting through the link. Here and on every nomination change, includePoints
    /// asks for each game's points so far, how many need a teach for it and the club's table-teach default.
    /// </summary>
    Task<ApiResult<HostCallView>> GetHostCallAsync(string link, Guid nightId, Guid personId, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string link, string query, IReadOnlyCollection<string>? gameTypes = null, string? sort = null, bool clubGamesOnly = false, bool otherBggGamesOnly = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> WithdrawNominationAsync(string link, Guid nightId, Guid personId, Guid nominationId, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> MarkPreferredAsync(string link, Guid nightId, Guid personId, Guid nominationId, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> SetPlayersAsync(string link, Guid nightId, Guid personId, Guid nominationId, int minPlayers, int maxPlayers, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> AddExpansionAsync(string link, Guid nightId, Guid personId, Guid nominationId, int? bggId, string name, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> RemoveExpansionAsync(string link, Guid nightId, Guid personId, Guid nominationId, string name, bool includePoints = false, CancellationToken ct = default);

    // Organiser seating (signed-in organisers only).

    /// <summary>Scores, games that run, draft tables and the unseated list for the current game night.</summary>
    Task<ApiResult<SeatingView>> GetSeatingAsync(CancellationToken ct = default);
    /// <summary>Points and voters by game, the strategies offered and the unseated list (Build tables).</summary>
    Task<ApiResult<BuildTablesView>> GetVotersAsync(Guid gameNightId, CancellationToken ct = default);
    /// <summary>The organiser ticks the offers that run; the draft gets one table each.</summary>
    Task<ApiResult<SeatingView>> SetGamesThatRunAsync(Guid gameNightId, IReadOnlyList<Guid> offerIds, CancellationToken ct = default);
    /// <summary>Run a table building strategy (ByHand, Borda or Stv) and take its draft; gamesToRun null lets the strategy propose the number.</summary>
    Task<ApiResult<SeatingView>> BuildTablesAsync(Guid gameNightId, string strategy, int? gamesToRun = null, CancellationToken ct = default);
    Task<ApiResult<SeatingView>> SeatAsync(Guid gameNightId, Guid personId, int tableNo, CancellationToken ct = default);
    Task<ApiResult<SeatingView>> UnseatAsync(Guid gameNightId, Guid personId, CancellationToken ct = default);

    /// <summary>Organisers: change a draft table's host (null: its host stays) and its fewest and most players.</summary>
    Task<ApiResult<SeatingView>> SetTableAsync(Guid gameNightId, int tableNo, Guid? hostId, int minPlayers, int maxPlayers, CancellationToken ct = default);
    Task<ApiResult<PublishView>> PublishTablesAsync(Guid gameNightId, CancellationToken ct = default);

    // Host call (signed-in members).

    /// <summary>The current night's host call and the signed-in member's own nominations.</summary>
    Task<ApiResult<HostCallView>> GetHostCallAsync(bool includePoints = false, CancellationToken ct = default);
    /// <summary>
    /// Search the club's own games and BGG by name or a pasted BGG link; with <paramref name="clubGamesOnly"/>, the club's own
    /// games alone, without waiting for BGG; with <paramref name="otherBggGamesOnly"/>, BGG's other games alone, as many as would
    /// follow the club's games within the 10. Asking for both is refused.
    /// </summary>
    Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string query, IReadOnlyCollection<string>? gameTypes = null, string? sort = null, bool clubGamesOnly = false, bool otherBggGamesOnly = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> WithdrawNominationAsync(Guid gameNightId, Guid nominationId, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> MarkPreferredAsync(Guid gameNightId, Guid nominationId, bool includePoints = false, CancellationToken ct = default);
    /// <summary>Set the players a nomination runs for (FR-037).</summary>
    Task<ApiResult<HostCallView>> SetPlayersAsync(Guid gameNightId, Guid nominationId, int minPlayers, int maxPlayers, bool includePoints = false, CancellationToken ct = default);
    /// <summary>Add an expansion: one from BGG's list (bggId) or free text (bggId null).</summary>
    Task<ApiResult<HostCallView>> AddExpansionAsync(Guid gameNightId, Guid nominationId, int? bggId, string name, bool includePoints = false, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> RemoveExpansionAsync(Guid gameNightId, Guid nominationId, string name, bool includePoints = false, CancellationToken ct = default);

    // Members (signed-in organisers only).

    /// <summary>The club link, members and name-only members.</summary>
    Task<ApiResult<MembersView>> GetMembersAsync(CancellationToken ct = default);
    Task<ApiResult<MembersView>> AddNameOnlyMemberAsync(string name, CancellationToken ct = default);
    /// <summary>Merge a name-only member into an account; their registrations and votes move to it.</summary>
    Task<ApiResult<MembersView>> MergeAsync(Guid nameOnlyId, Guid accountId, CancellationToken ct = default);
    /// <summary>Make a member with an account an organiser (FR-042).</summary>
    Task<ApiResult<MembersView>> MakeOrganiserAsync(Guid personId, CancellationToken ct = default);
    /// <summary>Step an organiser down to member, yourself included; the club keeps its organiser minimum (FR-042).</summary>
    Task<ApiResult<MembersView>> StepDownAsync(Guid personId, CancellationToken ct = default);
    /// <summary>The club's one link, as a path (/n/{link}).</summary>
    Task<ApiResult<ClubLinkView>> GetClubLinkAsync(CancellationToken ct = default);
    /// <summary>Any signed-in member: the club's current link (a path, /n/{link}); a deployment has one club.</summary>
    Task<ApiResult<ClubLinkView>> GetMyClubLinkAsync(CancellationToken ct = default);
    /// <summary>Reset the club link: the old link, and every browser it remembered, stop working at once.</summary>
    Task<ApiResult<MembersView>> ResetClubLinkAsync(CancellationToken ct = default);

    /// <summary>Organisers: where the current night stands, and the WhatsApp reminder text.</summary>
    Task<ApiResult<DashboardView>> GetDashboardAsync(bool includeTablesPublished = false, CancellationToken ct = default);

    // The club's look, on every page (docs/archive/design.md, Layout and club theme).

    Task<ClubLookView> GetClubLookAsync(CancellationToken ct = default);

    /// <summary>Organisers: choose the club's theme by name (neutral, ssbg).</summary>
    Task<ApiResult<ClubLookView>> SetThemeAsync(string theme, CancellationToken ct = default);
    /// <summary>Organisers: the club's theme and every theme it can choose (FR-038); each passes AA contrast (FR-033).</summary>
    Task<ApiResult<ThemeSettingsView>> GetThemeSettingsAsync(CancellationToken ct = default);

    // The signed-in member's emails.

    Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetMyChannelsAsync(CancellationToken ct = default);
    Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetMyChannelAsync(string kind, bool on, CancellationToken ct = default);

}
