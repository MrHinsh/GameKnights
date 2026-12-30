using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// The signed-in account holder's own journey, with no club link to hand: who they are, the upcoming
/// nights, registering or withdrawing, their picks and where they sit. An account is the key here, so
/// the club's current link is supplied inside the API and the person always acts as themselves (the
/// signed-in channel); the MCP server's tools use these operations. Composes; holds no rules.
/// </summary>
public sealed class MeScreen(
    CurrentMember current,
    IPeopleQueries people,
    IMembershipQueries membership,
    IClubLink clubLink,
    IGameNightQueries nights,
    ISelectionQueries selection,
    ISeatingQueries seating,
    SeatingScreen seatingScreen,
    OpenLinkScreen openLink,
    IMyAccount account,
    ClubAccess access)
{
    public async Task<ApiResult<MeView>> GetAsync(CancellationToken ct)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<MeView>();
        }

        var role = await membership.GetRoleAsync(me.Id, ct);
        var mine = await account.GetAsync(me.Id, ct);
        return ApiResult<MeView>.Success(new MeView(
            me.Id.Value, me.DisplayName, role?.ToString(), role is not null && await membership.IsSystemAdminAsync(me.Id, ct),
            mine is null ? null : SignInOf(mine), mine is null ? null : NotificationsEmailOf(mine)));
    }

    /// <summary>The club's name and theme for anyone, Your name for anyone signed in with an account, and the club link for a member.</summary>
    public async Task<ApiResult<MyClubView>> GetClubAsync(CancellationToken ct)
    {
        var look = ClubLookView.From(await membership.GetClubSettingsAsync(ct));
        var me = await AccountAsync(ct);
        var isMember = me is not null && await membership.GetRoleAsync(me.Id, ct) is not null;
        return ApiResult<MyClubView>.Success(new MyClubView(
            look.ClubName,
            look.Theme,
            me?.DisplayName,
            isMember ? "/n/" + Uri.EscapeDataString(await clubLink.GetTokenAsync(ct)) : null));
    }

    /// <summary>
    /// The nights list through the shared paging contract (FR-101-6, FR-309-2): search matches a night's name, venue or
    /// date; filter is "all" or "coming" (nights the caller is coming to); pageSize 25 or 50, a page past the end the
    /// last. With none of them, every night as before. The nights' own details, and for "coming" who is coming, choose the
    /// nights; the rest is read only for the nights given.
    /// </summary>
    public async Task<ApiResult<AttendeeNightsView>> GetNightsAsync(string? search, string? filter, int? page, int? pageSize, CancellationToken ct)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<AttendeeNightsView>();
        }

        if (await access.CheckAsync(null, ct) is { } refusal)
        {
            return ApiResult<AttendeeNightsView>.Fail(refusal);
        }

        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        filter = string.IsNullOrWhiteSpace(filter) ? null : filter.Trim().ToLowerInvariant();
        var narrowed = search is not null || filter is not null || page is not null || pageSize is not null;
        if (filter is not (null or "all" or "coming"))
        {
            return ApiResult<AttendeeNightsView>.Fail("filter-invalid", "Filter is all or coming.");
        }

        var en = System.Globalization.CultureInfo.GetCultureInfo("en-GB");
        var upcoming = await nights.GetUpcomingAsync(ct);
        var coming = filter == "coming" ? await nights.GetRegistrationsAsync(upcoming.Select(n => n.Id).ToList(), ct) : null;
        var rows = upcoming
            .Where(n => coming is null || coming[n.Id].Any(r => r.PersonId == me.Id))
            .Where(n => search is null
                || (n.Name ?? "").Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || n.Venue.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || n.Date.ToString("dddd d MMMM yyyy", en).Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        var paged = Paging.Page(rows, page ?? (pageSize is null ? null : 1), pageSize ?? (page is null ? null : Paging.DefaultPageSize));
        if (!paged.IsSuccess)
        {
            return ApiResult<AttendeeNightsView>.Fail(paged.Refusal!);
        }

        var p = paged.Value!;
        var ids = p.Items.Select(n => n.Id).ToList();
        var phases = await selection.GetPhasesAsync(ids, ct);
        var registrations = coming ?? await nights.GetRegistrationsAsync(ids, ct);
        var hosts = await selection.GetHostsAsync(ids, ct);
        var withTables = await seating.GetNightsWithPublishedTablesAsync(ids, ct);
        var list = p.Items.Select(n => OpenLinkScreen.ToView(n, phases[n.Id], registrations[n.Id]) with
        {
            TablesPublished = withTables.Contains(n.Id),
            HostIds = hosts[n.Id].Select(h => h.Value).ToList(),
        }).ToList();
        var club = (await membership.GetClubSettingsAsync(ct)).Name;
        return ApiResult<AttendeeNightsView>.Success(narrowed
            ? new AttendeeNightsView(club, list, me.Id.Value, null, p.Total, p.Page, p.PageSize)
            : new AttendeeNightsView(club, list, me.Id.Value));
    }

    /// <summary>The current night's id and date, for a member of the club.</summary>
    public async Task<ApiResult<CurrentNightView>> GetCurrentNightAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is null ? MembersOnly<CurrentNightView>()
        : await access.CheckAsync(null, ct) is { } refusal ? ApiResult<CurrentNightView>.Fail(refusal)
        : await nights.GetCurrentAsync(ct) is { } night ? ApiResult<CurrentNightView>.Success(new CurrentNightView(night.Id.Value, night.Date))
        : NoNightComingUp<CurrentNightView>();

    /// <summary>The next night the person is coming to, or else the current night, for a member of the club.</summary>
    public async Task<ApiResult<MyNextNightView>> GetNextNightAsync(CancellationToken ct) =>
        await AccountAsync(ct) is not { } me ? MembersOnly<MyNextNightView>()
        : await access.CheckAsync(null, ct) is { } refusal ? ApiResult<MyNextNightView>.Fail(refusal)
        : await nights.GetNextNightOfAsync(me.Id, ct) is { } night ? ApiResult<MyNextNightView>.Success(new MyNextNightView(night.Id.Value, night.Date))
        : NoNightComingUp<MyNextNightView>();

    private static ApiResult<T> NoNightComingUp<T>() => ApiResult<T>.Fail("night-not-found", "There is no game night coming up.");

    /// <summary>
    /// The night with its offered games narrowed by the game-list filters (FR-312-2), the same rules as the Night page and
    /// My picks; "hide what I've picked" leaves out the signed-in caller's own ranked picks only.
    /// </summary>
    public async Task<ApiResult<OpenLinkView>> GetNightAsync(Guid night, OfferedGameListFilter filter, NightParts parts, CancellationToken ct)
    {
        if (Problem(filter) is { } problem)
        {
            return ApiResult<OpenLinkView>.Fail("invalid-filter", problem);
        }

        var result = await AsMemberAsync(link => openLink.GetAsync(link, night, parts, openAs: null, ct), ct);
        if (!result.Ok || result.Value is not { OfferedGames: { } offered } view || !filter.Any)
        {
            return result;
        }

        var mine = view.SignedInAs is { } me ? view.Participants?.FirstOrDefault(p => p.Id == me)?.Picks : null;
        var shown = filter.Finder.ApplyListFilters(offered, mine ?? []).ToList();
        return ApiResult<OpenLinkView>.Success(view with { OfferedGames = shown, OfferedTotal = offered.Count });
    }

    /// <summary>A night's offered games alone, for a member of the club, by the same filters as the night, and a search of their names, hosts and who picked them.</summary>
    public async Task<ApiResult<OfferedGamesView>> GetOfferedGamesAsync(Guid night, OfferedGameListFilter filter, string? search, CancellationToken ct)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<OfferedGamesView>();
        }

        if (await access.CheckAsync(null, ct) is { } refusal)
        {
            return ApiResult<OfferedGamesView>.Fail(refusal);
        }

        return Problem(filter) is { } problem
            ? ApiResult<OfferedGamesView>.Fail("invalid-filter", problem)
            : await openLink.GetOfferedGamesAsync(me.Id, night, filter, search, ct);
    }

    /// <summary>What can be picked on a night, for a member of the club: its places, its mode and the offered games' names.</summary>
    public async Task<ApiResult<OfferedGamesToPickView>> GetOfferedGamesToPickAsync(Guid night, CancellationToken ct) =>
        await AccountAsync(ct) is null ? MembersOnly<OfferedGamesToPickView>()
        : await access.CheckAsync(null, ct) is { } refusal ? ApiResult<OfferedGamesToPickView>.Fail(refusal)
        : await openLink.GetOfferedGamesToPickAsync(night, ct);

    private static string? Problem(OfferedGameListFilter filter) =>
        !string.IsNullOrWhiteSpace(filter.PlayTime) && OfferedGameFinder.PlayTimeMinutes(filter.PlayTime) is null ? "playTime is short, medium or long."
        : filter.Players is < 1 ? "players is a number of players, 1 or more."
        : null;

    public Task<ApiResult<PersonView>> RegisterAsync(Guid night, CancellationToken ct) =>
        AsMeAsync((link, me) => openLink.RegisterExistingAsync(link, night, me.Id.Value, ct), ct);

    public Task<ApiResult<bool>> WithdrawAsync(Guid night, CancellationToken ct) =>
        AsMeAsync((link, me) => openLink.WithdrawAsync(link, night, me.Id.Value, ct), ct);

    public Task<ApiResult<BallotView>> GetBallotAsync(Guid night, bool includeRemembered, CancellationToken ct) =>
        AsMeAsync((link, me) => openLink.GetBallotAsync(link, night, me.Id.Value, includeRemembered, ct), ct);

    public Task<ApiResult<BallotView>> SaveBallotAsync(Guid night, BallotInput ballot, CancellationToken ct) =>
        AsMeAsync((link, me) => openLink.SaveBallotAsync(link, night, me.Id.Value, ballot, ct), ct);

    /// <summary>Where the person sits on a night, once its tables are published.</summary>
    public async Task<ApiResult<MyTableView>> GetMyTableAsync(Guid night, CancellationToken ct)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<MyTableView>();
        }

        var nightId = new GameNightId(night);
        if (await nights.GetAsync(nightId, ct) is not { } details)
        {
            return ApiResult<MyTableView>.Fail("night-not-found", "There is no game night with that id.");
        }

        if (await seating.GetTableOfAsync(nightId, me.Id, ct) is not { } mine)
        {
            // The tables just looked through, not read again: null until they are published.
            var published = await seating.GetPublishedAsync(nightId, ct) is not null;
            return ApiResult<MyTableView>.Success(new MyTableView(night, details.Date, published, null, false));
        }

        var shown = await seatingScreen.PublishedTablesAsync(new Dictionary<GameNightId, IReadOnlyList<TableDto>> { [nightId] = [mine] }, ct);
        return ApiResult<MyTableView>.Success(new MyTableView(night, details.Date, true, shown[nightId][0], mine.Host == me.Id));
    }

    /// <summary>My account (board 22): name, sign-in email and optional BoardGameGeek username.</summary>
    public async Task<ApiResult<MyAccountView>> GetAccountAsync(CancellationToken ct) =>
        await AccountAsync(ct) is { } me && await account.GetAsync(me.Id, ct) is { } mine
            ? ApiResult<MyAccountView>.Success(await WithClubAsync(ToView(mine), ct))
            : MembersOnly<MyAccountView>();

    /// <summary>Change my name and BoardGameGeek username (empty clears it); audited as me.</summary>
    public async Task<ApiResult<MyAccountView>> SaveAccountAsync(MyAccountChange change, CancellationToken ct)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<MyAccountView>();
        }

        var saved = await account.SaveAsync(me.Id, change.Name ?? "", change.BggUsername, ct, change.BgaUsername);
        return saved.IsSuccess ? ApiResult<MyAccountView>.Success(await WithClubAsync(ToView(saved.Value!), ct)) : OpenLinkScreen.Fail<MyAccountView>(saved.Refusal!);
    }

    /// <summary>Set, change or clear where my emails go (FR-027b, T251); the format is checked; audited as me.</summary>
    public async Task<ApiResult<MyAccountView>> SetNotificationsEmailAsync(NotificationsEmailChange change, CancellationToken ct)
    {
        if (await AccountAsync(ct) is not { } me)
        {
            return MembersOnly<MyAccountView>();
        }

        var saved = await account.SetNotificationsEmailAsync(me.Id, change.Email, ct);
        return saved.IsSuccess ? ApiResult<MyAccountView>.Success(await WithClubAsync(ToView(saved.Value!), ct)) : OpenLinkScreen.Fail<MyAccountView>(saved.Refusal!);
    }

    /// <summary>My account shows the club's presentation next to my own (#113, board My account).</summary>
    private async Task<MyAccountView> WithClubAsync(MyAccountView v, CancellationToken ct) =>
        v with { ClubNightPresentation = (await membership.GetClubSettingsAsync(ct)).NightPresentation };

    private static MyAccountView ToView(MyAccountDto a) =>
        new(a.Id.Value, a.DisplayName, a.Email, a.BggUsername, a.BgaUsername, SignInOf(a), NotificationsEmailOf(a), a.NightPresentation);

    private static SignInView SignInOf(MyAccountDto a) => new(a.SignInProvider, a.SignInDisplay);

    private static NotificationsEmailView NotificationsEmailOf(MyAccountDto a) => new(a.NotificationsEmail, a.NotificationsEmailConfirmed);

    private async Task<ApiResult<T>> AsMeAsync<T>(Func<string, PersonSummary, Task<ApiResult<T>>> action, CancellationToken ct) =>
        await AccountAsync(ct) is { } me ? await action(await clubLink.GetTokenAsync(ct), me) : MembersOnly<T>();

    /// <summary>For the reads that show who else is coming: the caller must be of the club, as signing in alone is not joining.</summary>
    private Task<ApiResult<T>> AsMemberAsync<T>(Func<string, Task<ApiResult<T>>> action, CancellationToken ct) =>
        AsMeAsync(async (link, _) => await access.CheckAsync(null, ct) is { } refused ? ApiResult<T>.Fail(refused) : await action(link), ct);

    private async Task<PersonSummary?> AccountAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } id && await people.GetAsync(id, ct) is { Kind: PersonKindDto.Account } p ? p : null;

    private static ApiResult<T> MembersOnly<T>() => ApiResult<T>.Fail("members-only", "Sign in with your account first.");
}
