using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// The signed-in account holder's own journey, with no club link: who they are, the upcoming nights,
/// registering, their picks and their table. The MCP server's tools use these (account holders only).
/// </summary>
public partial interface IClubApi
{
    /// <summary>Who is signed in, and their role in the club.</summary>
    Task<ApiResult<MeView>> GetMeAsync(CancellationToken ct = default);
    /// <summary>The club as the caller sees it, for the frame around every page; anyone may ask.</summary>
    Task<ApiResult<MyClubView>> GetMyClubAsync(CancellationToken ct = default);
    /// <summary>Every upcoming night, and which ones the signed-in person is coming to (SignedInAs is in RegisteredIds).</summary>
    Task<ApiResult<AttendeeNightsView>> GetMyNightsAsync(CancellationToken ct = default);
    /// <summary>
    /// The nights list searched (a night's name, venue or date), filtered (all or coming) and paged (25 or 50; a page past
    /// the end gives the last), with Total, Page and PageSize set (FR-101-6).
    /// </summary>
    Task<ApiResult<AttendeeNightsView>> GetMyNightsAsync(string? search, string? filter, int? page, int? pageSize, CancellationToken ct = default);
    /// <summary>The next night the signed-in person is coming to, or else the current night: its id and date.</summary>
    Task<ApiResult<MyNextNightView>> GetMyNextNightAsync(CancellationToken ct = default);
    /// <summary>One night in full: offered games, who is coming and their picks, and the parts asked for.</summary>
    Task<ApiResult<OpenLinkView>> GetMyNightAsync(Guid nightId, NightParts? parts = null, CancellationToken ct = default);
    /// <summary>
    /// One night with its offered games filtered (FR-312-2): <c>players</c> (a game for at least that many), <c>playTime</c>
    /// (short, medium or long: up to 30, 60 or 120 minutes), <c>teaching</c> (true: a host teaches it) and <c>hidePicked</c>
    /// (leaves out the signed-in caller's own ranked picks). OfferedTotal is how many the night offers.
    /// </summary>
    Task<ApiResult<OpenLinkView>> GetMyNightAsync(Guid nightId, OfferedGameListFilter filter, NightParts? parts = null, CancellationToken ct = default);
    /// <summary>A night's offered games alone, by the same filters as the night, and a search of their names, hosts and who picked them.</summary>
    Task<ApiResult<OfferedGamesView>> GetOfferedGamesAsync(Guid nightId, OfferedGameListFilter? filter = null, string? search = null, CancellationToken ct = default);
    /// <summary>What I can pick on a night: its places, its mode and the offered games' names, without who is coming or their picks.</summary>
    Task<ApiResult<OfferedGamesToPickView>> GetOfferedGamesToPickAsync(Guid nightId, CancellationToken ct = default);
    Task<ApiResult<PersonView>> RegisterMeAsync(Guid nightId, CancellationToken ct = default);
    Task<ApiResult<bool>> WithdrawMeAsync(Guid nightId, CancellationToken ct = default);
    /// <summary>My picks on a night; with <c>includeRemembered</c>, also my last OK or Not for me on its games I have not marked.</summary>
    Task<ApiResult<BallotView>> GetMyBallotAsync(Guid nightId, bool includeRemembered = false, CancellationToken ct = default);
    Task<ApiResult<BallotView>> SaveMyBallotAsync(Guid nightId, BallotInput ballot, CancellationToken ct = default);
    /// <summary>Where the signed-in person sits on a night, once its tables are published.</summary>
    Task<ApiResult<MyTableView>> GetMyTableAsync(Guid nightId, CancellationToken ct = default);
    /// <summary>My account (board 22): name, sign-in email and optional BoardGameGeek username.</summary>
    Task<ApiResult<MyAccountView>> GetMyAccountAsync(CancellationToken ct = default);
    /// <summary>Change my name and BoardGameGeek username (empty clears it).</summary>
    Task<ApiResult<MyAccountView>> SaveMyAccountAsync(MyAccountChange change, CancellationToken ct = default);
    /// <summary>Set, change or clear where my emails go (FR-027b, T251); with none, no emails are sent.</summary>
    Task<ApiResult<MyAccountView>> SetNotificationsEmailAsync(NotificationsEmailChange change, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<MeView>> GetMeAsync(CancellationToken ct = default) =>
        SendAsync<MeView>(HttpMethod.Get, "api/me", null, ct);

    public Task<ApiResult<MyClubView>> GetMyClubAsync(CancellationToken ct = default) =>
        SendAsync<MyClubView>(HttpMethod.Get, "api/me/club", null, ct);

    public Task<ApiResult<AttendeeNightsView>> GetMyNightsAsync(CancellationToken ct = default) =>
        SendAsync<AttendeeNightsView>(HttpMethod.Get, "api/me/nights", null, ct);

    public Task<ApiResult<AttendeeNightsView>> GetMyNightsAsync(string? search, string? filter, int? page, int? pageSize, CancellationToken ct = default) =>
        SendAsync<AttendeeNightsView>(HttpMethod.Get, "api/me/nights" + Paging.Query(search, filter, page, pageSize), null, ct);

    public Task<ApiResult<MyNextNightView>> GetMyNextNightAsync(CancellationToken ct = default) =>
        SendAsync<MyNextNightView>(HttpMethod.Get, "api/me/nights/next", null, ct);

    public Task<ApiResult<OpenLinkView>> GetMyNightAsync(Guid nightId, NightParts? parts = null, CancellationToken ct = default) =>
        GetMyNightAsync(nightId, new OfferedGameListFilter(), parts, ct);

    public Task<ApiResult<OpenLinkView>> GetMyNightAsync(Guid nightId, OfferedGameListFilter filter, NightParts? parts = null, CancellationToken ct = default) =>
        SendAsync<OpenLinkView>(HttpMethod.Get, $"api/me/nights/{nightId}{Joined(filter.Query(), Query(Of(parts)))}", null, ct);

    public Task<ApiResult<OfferedGamesView>> GetOfferedGamesAsync(Guid nightId, OfferedGameListFilter? filter = null, string? search = null, CancellationToken ct = default) =>
        SendAsync<OfferedGamesView>(HttpMethod.Get, $"api/me/nights/{nightId}/offered-games{Joined(filter?.Query() ?? "", Query(("search", search)))}", null, ct);

    public Task<ApiResult<OfferedGamesToPickView>> GetOfferedGamesToPickAsync(Guid nightId, CancellationToken ct = default) =>
        SendAsync<OfferedGamesToPickView>(HttpMethod.Get, $"api/me/nights/{nightId}/offered-games/to-pick", null, ct);

    /// <summary>Two query strings as one.</summary>
    private static string Joined(string first, string second) => first.Length > 0 && second.Length > 0 ? $"{first}&{second[1..]}" : first + second;

    public Task<ApiResult<PersonView>> RegisterMeAsync(Guid nightId, CancellationToken ct = default) =>
        SendAsync<PersonView>(HttpMethod.Put, $"api/me/nights/{nightId}/registration", null, ct);

    public Task<ApiResult<bool>> WithdrawMeAsync(Guid nightId, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Delete, $"api/me/nights/{nightId}/registration", null, ct);

    public Task<ApiResult<BallotView>> GetMyBallotAsync(Guid nightId, bool includeRemembered = false, CancellationToken ct = default) =>
        SendAsync<BallotView>(HttpMethod.Get, $"api/me/nights/{nightId}/ballot{Query(("includeRemembered", Asked(includeRemembered)))}", null, ct);

    public Task<ApiResult<BallotView>> SaveMyBallotAsync(Guid nightId, BallotInput ballot, CancellationToken ct = default) =>
        SendAsync<BallotView>(HttpMethod.Put, $"api/me/nights/{nightId}/ballot", ballot, ct);

    public Task<ApiResult<MyTableView>> GetMyTableAsync(Guid nightId, CancellationToken ct = default) =>
        SendAsync<MyTableView>(HttpMethod.Get, $"api/me/nights/{nightId}/table", null, ct);

    public Task<ApiResult<MyAccountView>> GetMyAccountAsync(CancellationToken ct = default) =>
        SendAsync<MyAccountView>(HttpMethod.Get, "api/me/account", null, ct);

    public Task<ApiResult<MyAccountView>> SaveMyAccountAsync(MyAccountChange change, CancellationToken ct = default) =>
        SendAsync<MyAccountView>(HttpMethod.Put, "api/me/account", change, ct);

    public Task<ApiResult<MyAccountView>> SetNotificationsEmailAsync(NotificationsEmailChange change, CancellationToken ct = default) =>
        SendAsync<MyAccountView>(HttpMethod.Put, "api/me/notifications-email", change, ct);
}