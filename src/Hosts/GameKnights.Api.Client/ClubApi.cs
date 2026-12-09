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
public interface IClubApi
{
    Task<ApiResult<OpenLinkView>> GetOpenLinkAsync(string link, CancellationToken ct = default);
    /// <summary>Register a new name-only member (or re-register an existing one by name).</summary>
    Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, string name, CancellationToken ct = default);
    Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid personId, CancellationToken ct = default);
    Task<ApiResult<bool>> WithdrawAsync(string link, Guid personId, CancellationToken ct = default);
    Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid personId, CancellationToken ct = default);
    Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid personId, BallotInput ballot, CancellationToken ct = default);
    /// <summary>Be told each game's ranked count (game id → count) whenever it changes. Dispose to stop.</summary>
    IDisposable WatchRankedCounts(Guid gameNightId, Action<IReadOnlyDictionary<Guid, int>> onChange);
    // The club's link as the full attendee system: every upcoming night, by night id (no account).

    /// <summary>Every upcoming game night the link opens, and the names to pick from.</summary>
    Task<ApiResult<AttendeeNightsView>> GetAttendeeNightsAsync(string link, CancellationToken ct = default);
    /// <summary>Join through the link as a name-only member (a new name, or an existing one returned as is).</summary>
    Task<ApiResult<PersonView>> JoinByNameAsync(string link, string name, CancellationToken ct = default);
    Task<ApiResult<OpenLinkView>> GetNightAsync(string link, Guid nightId, CancellationToken ct = default);
    Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, Guid nightId, string name, CancellationToken ct = default);
    Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid nightId, Guid personId, CancellationToken ct = default);
    Task<ApiResult<bool>> WithdrawAsync(string link, Guid nightId, Guid personId, CancellationToken ct = default);
    Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid nightId, Guid personId, BallotInput ballot, CancellationToken ct = default);
    /// <summary>The host call for one night, for the person acting through the link.</summary>
    Task<ApiResult<HostCallView>> GetHostCallAsync(string link, Guid nightId, Guid personId, CancellationToken ct = default);
    Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string link, string query, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> NominateAsync(string link, Guid nightId, Guid personId, int bggId, bool preferred, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> WithdrawNominationAsync(string link, Guid nightId, Guid personId, Guid nominationId, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> MarkPreferredAsync(string link, Guid nightId, Guid personId, Guid nominationId, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> SetPlayersAsync(string link, Guid nightId, Guid personId, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> AddExpansionAsync(string link, Guid nightId, Guid personId, Guid nominationId, int? bggId, string name, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> RemoveExpansionAsync(string link, Guid nightId, Guid personId, Guid nominationId, string name, CancellationToken ct = default);

    // Organiser seating (signed-in organisers only).

    /// <summary>Scores, games that run, draft tables and the unseated list for the current game night.</summary>
    Task<ApiResult<SeatingView>> GetSeatingAsync(CancellationToken ct = default);
    /// <summary>Score the votes and decide the games that run; the draft gets one table per game.</summary>
    Task<ApiResult<SeatingView>> ChooseGamesThatRunAsync(Guid gameNightId, CancellationToken ct = default);
    Task<ApiResult<SeatingView>> SeatAsync(Guid gameNightId, Guid personId, int tableNo, CancellationToken ct = default);
    Task<ApiResult<SeatingView>> UnseatAsync(Guid gameNightId, Guid personId, CancellationToken ct = default);
    Task<ApiResult<PublishView>> PublishTablesAsync(Guid gameNightId, CancellationToken ct = default);

    // Host call (signed-in members).

    /// <summary>The current night's host call and the signed-in member's own nominations.</summary>
    Task<ApiResult<HostCallView>> GetHostCallAsync(CancellationToken ct = default);
    /// <summary>Search cached games, then BGG, by name or a pasted BGG link.</summary>
    Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string query, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> NominateAsync(Guid gameNightId, int bggId, bool preferred, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> WithdrawNominationAsync(Guid gameNightId, Guid nominationId, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> MarkPreferredAsync(Guid gameNightId, Guid nominationId, CancellationToken ct = default);
    /// <summary>Set the players a nomination runs for (FR-037).</summary>
    Task<ApiResult<HostCallView>> SetPlayersAsync(Guid gameNightId, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct = default);
    /// <summary>Add an expansion: one from BGG's list (bggId) or free text (bggId null).</summary>
    Task<ApiResult<HostCallView>> AddExpansionAsync(Guid gameNightId, Guid nominationId, int? bggId, string name, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> RemoveExpansionAsync(Guid gameNightId, Guid nominationId, string name, CancellationToken ct = default);

    // Members (signed-in organisers only).

    /// <summary>Invite link, the current night's open link, members and name-only members.</summary>
    Task<ApiResult<MembersView>> GetMembersAsync(CancellationToken ct = default);
    Task<ApiResult<MembersView>> AddNameOnlyMemberAsync(string name, CancellationToken ct = default);
    /// <summary>Merge a name-only member into an account; their registrations and votes move to it.</summary>
    Task<ApiResult<MembersView>> MergeAsync(Guid nameOnlyId, Guid accountId, CancellationToken ct = default);
    /// <summary>Make a member with an account an organiser (FR-042).</summary>
    Task<ApiResult<MembersView>> MakeOrganiserAsync(Guid personId, CancellationToken ct = default);
    /// <summary>Step an organiser down to member, yourself included; the club keeps its organiser minimum (FR-042).</summary>
    Task<ApiResult<MembersView>> StepDownAsync(Guid personId, CancellationToken ct = default);
    /// <summary>Replace the open link: the old one stops working at once.</summary>
    Task<ApiResult<MembersView>> ReplaceOpenLinkAsync(Guid gameNightId, CancellationToken ct = default);
    /// <summary>Close the open link: it still shows the night, but only signed-in members can make changes.</summary>
    Task<ApiResult<MembersView>> CloseOpenLinkAsync(Guid gameNightId, CancellationToken ct = default);

    /// <summary>The published tables behind a signed tables link, first names only. No sign-in.</summary>
    Task<ApiResult<PublicTablesView>> GetPublishedTablesAsync(string token, CancellationToken ct = default);

    /// <summary>Organisers: where the current night stands, and the WhatsApp reminder text.</summary>
    Task<ApiResult<DashboardView>> GetDashboardAsync(CancellationToken ct = default);

    // The club's look, on every page (docs/design.md, Layout and club theme).

    Task<ClubLookView> GetClubLookAsync(CancellationToken ct = default);

    /// <summary>Organisers: choose the club's theme by name (neutral, ssbg).</summary>
    Task<ApiResult<ClubLookView>> SetThemeAsync(string theme, CancellationToken ct = default);

    // The signed-in member's emails.

    Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetMyChannelsAsync(CancellationToken ct = default);
    Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetMyChannelAsync(string kind, bool on, CancellationToken ct = default);
}
