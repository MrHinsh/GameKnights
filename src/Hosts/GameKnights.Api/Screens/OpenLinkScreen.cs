using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.Options;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Api.Screens;

/// <summary>
/// The club link as the full attendee system, with no account: the club's one link shows every
/// upcoming game night (and, once published, each night's tables), and anyone with it can register a name, rank games, nominate games
/// and nominate, withdraw, and change entries of name-only members, on any of those nights. The link is
/// resolved here to the night(s), the person acting and the channel before the capabilities' use cases
/// are called. Composes People, GameNights, Selection and Games; holds no rules.
/// </summary>
public sealed class OpenLinkScreen(
    IGameNightQueries nights,
    IPeopleQueries people,
    IMembershipQueries membership,
    ISelectionQueries selection,
    IGameQueries games,
    IAddNameOnlyMember addNameOnly,
    IRegister register,
    IRankOfferedGames rank,
    IClubLink clubLink,
    SeatingScreen seatingScreen,
    IFindAGame find,
    IClubCollection collection,
    HostCallScreen hostCall,
    CurrentMember current,
    OptionRegistry<ITableBuildingStrategy> tableBuilding,
    ISeatingQueries seating,
    NightViewer viewer,
    WithdrawFromNightScreen withdraw,
    GameKnights.Api.Auth.MemberAsking asking)
{
    /// <summary>What the club link gives access to: every upcoming night, the current one first.</summary>
    private sealed record LinkAccess(GameNightId? DefaultNight);

    /// <summary>True when the link is the club's current link: a browser that came through it may come back.</summary>
    public Task<bool> IsUsableLinkAsync(string link, CancellationToken ct) => clubLink.IsCurrentAsync(link, ct);

    /// <summary>
    /// Every upcoming game night, of every series and one-offs. No list of names (FR-314-2): joining finds a name
    /// through <see cref="NameSuggestScreen"/>; <paramref name="you"/> gives back the viewer's own name alone.
    /// </summary>
    public Task<ApiResult<AttendeeNightsView>> GetNightsAsync(string link, CancellationToken ct) => GetNightsAsync(link, null, ct);

    /// <summary>Every upcoming game night, and the viewer's own name when <paramref name="you"/> names them.</summary>
    public async Task<ApiResult<AttendeeNightsView>> GetNightsAsync(string link, Guid? you, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        if (!access.IsSuccess)
        {
            return Fail<AttendeeNightsView>(access.Refusal!);
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var list = new List<AttendeeNightView>();
        foreach (var n in await nights.GetUpcomingAsync(ct))
        {
            var phases = await selection.GetPhasesAsync(n.Id, ct);
            var registrations = await nights.GetRegistrationsAsync(n.Id, ct);
            list.Add(new AttendeeNightView(
                n.Id.Value, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Capacity, n.Registered,
                phases.Select(p => new PhaseView(p.Kind.ToString(), p.OpensAt, p.ClosesAt, p.State.ToString())).ToList(),
                registrations.Select(r => r.PersonId.Value).ToList(),
                await seatingScreen.PublishedTablesAsync(n.Id, ct) is not null,
                n.Name,
                (await selection.GetOfferedGamesAsync(n.Id, ct)).SelectMany(o => o.Hosts.Select(h => h.Host.Value)).Distinct().ToList(),
                n.Status == GameNightStatusDto.Cancelled,
                (await nights.GetWaitingListAsync(n.Id, ct)).Select(r => r.PersonId.Value).ToList()));
        }

        // The name only for this browser's own remembered attendee (or the signed-in member): an id alone
        // never looks up someone else's name (FR-314-2).
        var asker = you is { } id && await asking.IsAsync(new PersonId(id)) ? await people.GetAsync(new PersonId(id), ct) : null;
        return ApiResult<AttendeeNightsView>.Success(new AttendeeNightsView(
            settings.Name,
            list,
            await SignedInAccountAsync(ct),
            asker is null ? null : ToView(asker)));
    }

    /// <summary>Join through the link as a name-only member, without registering for a night.</summary>
    public async Task<ApiResult<PersonView>> AddNameAsync(string link, string name, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        if (!access.IsSuccess)
        {
            return Fail<PersonView>(access.Refusal!);
        }

        var added = await addNameOnly.AddAsync(name, await current.GetPersonIdAsync(), Channel.OpenLink, ct);
        return added.IsSuccess ? ApiResult<PersonView>.Success(ToView(added.Value!)) : Fail<PersonView>(added.Refusal!);
    }

    public async Task<ApiResult<OpenLinkView>> GetAsync(string link, Guid night, CancellationToken ct)
    {
        var target = await ResolveNightAsync(link, night, ct);
        if (!target.IsSuccess)
        {
            return Fail<OpenLinkView>(target.Refusal!);
        }

        var nightId = target.Value;
        var details = (await nights.GetAsync(nightId, ct))!;
        var settings = await membership.GetClubSettingsAsync(ct);
        var phases = await selection.GetPhasesAsync(nightId, ct);
        var offered = await selection.GetOfferedGamesAsync(nightId, ct);
        var gameDetails = await games.GetManyAsync(offered.Select(o => o.GameId), ct);
        var registrations = await nights.GetRegistrationsAsync(nightId, ct);
        var hostIds = offered.SelectMany(o => o.Hosts.Select(h => h.Host));
        var names = await people.GetManyAsync(registrations.Select(r => r.PersonId).Concat(hostIds), ct);
        // The waiting list (#113), in join order, and what the caller may do on a full night.
        var waitingList = await nights.GetWaitingListAsync(nightId, ct);
        var waitingNames = await people.GetManyAsync(waitingList.Select(r => r.PersonId), ct);
        var caller = await viewer.CallerAsync(ct);
        var callerIsWaiting = caller is { } c && waitingList.Any(r => r.PersonId == c);
        var full = details.Capacity is { } limit && details.Registered >= limit;
        // Places are kept for the people waiting while anyone is on the list (FR-008), full or not.
        var callerMayWait = (full || waitingList.Count > 0) && details.Status == GameNightStatusDto.Open && !callerIsWaiting && (caller is null || registrations.All(r => r.PersonId != caller));

        // Votes are open, as on the sign-up sheet (FR-018, FR-032): everyone sees everyone's picks, by their "Your name".
        var ballots = (await selection.GetBallotsAsync(nightId, ct)).ToDictionary(b => b.PersonId);
        Func<PersonSummary, PersonView> linkView = ToView;
        var First = ShownNames(names);
        var hosting = hostIds.ToHashSet();
        var participants = registrations
            .Where(r => names.ContainsKey(r.PersonId))
            .Select(r =>
            {
                var b = ballots.GetValueOrDefault(r.PersonId);
                return new ParticipantView(
                    r.PersonId.Value, First(r.PersonId), names[r.PersonId].Kind == PersonKindDto.Account,
                    b?.Ranks.Select(g => g.Value).ToList() ?? [], b?.Ok.Select(g => g.Value).ToList() ?? [],
                    b?.IsDefault ?? false, hosting.Contains(r.PersonId), b?.No.Select(g => g.Value).ToList() ?? [], b?.Places?.Select(g => g.Value).ToList(), b?.AnyGame ?? false);
            })
            .ToList();

        var offeredViews = offered
            .Where(o => gameDetails.ContainsKey(o.GameId))
            .Select(o =>
            {
                var g = gameDetails[o.GameId];
                var pickedBy = ballots.Values
                    .Where(b => b.Ranks.Contains(o.GameId) && names.ContainsKey(b.PersonId))
                    .Select(b => new PickerView(First(b.PersonId), (b.Places ?? b.Ranks).ToList().IndexOf(o.GameId) + 1))
                    .OrderBy(p => p.Position).ThenBy(p => p.Name)
                    .ToList();
                return new OfferedGameView(
                    ToView(g),
                    o.Hosts.Select(h => First(h.Host) is var n && n != "?" ? n : "a host").ToList(),
                    o.RankedCount,
                    games.FitsTheNight(g, settings.TeachAllowanceMinutes ?? 0, willingToTeach: o.Hosts.Any(h => h.Teaching == TeachingChoice.WillingToTeach), details.StartTime, details.ClosingTime),
                    pickedBy,
                    // The host's expansions and player range (FR-037); several hosts: all their expansions, the widest range.
                    o.Hosts.SelectMany(h => h.Expansions).Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    o.Hosts.Count == 0 ? null : o.Hosts.Min(h => h.MinPlayers),
                    o.Hosts.Count == 0 ? null : o.Hosts.Max(h => h.MaxPlayers),
                    // How it is learned (FR-012b): willing to teach when any host is; the first tutorial link given (FR-012a).
                    (o.Hosts.Any(h => h.Teaching == TeachingChoice.WillingToTeach) ? TeachingChoice.WillingToTeach : o.Hosts.Select(h => h.Teaching).FirstOrDefault()).Words(),
                    o.Hosts.Select(h => h.TutorialLink).FirstOrDefault(l => l is not null),
                    // A host's first choice is the one most likely to run (board 1).
                    o.Hosts.Any(h => h.Preferred),
                    o.Hosts.Select(h => new NightNomination(h.NominationId, First(h.Host) is var n && n != "?" ? n : "a host", h.Number)).ToList());
            })
            .OrderBy(o => o.Game.Name)
            .ToList();

        var nightSettings = await selection.GetNightSettingsAsync(nightId, ct);
        var strategy = await seating.GetNightTableBuildingAsync(nightId, ct);
        return ApiResult<OpenLinkView>.Success(new OpenLinkView(
            nightId.Value,
            settings.Name,
            details.Date,
            details.StartTime,
            details.ClosingTime,
            details.Venue,
            details.Capacity,
            details.Registered,
            phases.Select(p => new PhaseView(p.Kind.ToString(), p.OpensAt, p.ClosesAt, p.State.ToString())).ToList(),
            offeredViews,
            registrations.Where(r => names.ContainsKey(r.PersonId)).Select(r => linkView(names[r.PersonId])).ToList(),
            // The ranks the night opened with (FR-040; T101), not the club's current setting.
            nightSettings.MaxRanks,
            participants,
            await SignedInAccountAsync(ct),
            await seatingScreen.PublishedTablesAsync(nightId, ct),
            // A night that starts as STV, the strategy Seating fixed when it opened (#117, FR-006), shows the OK mark and hides the no mark (FR-016b, T297).
            ShowOkMarks: Uses(strategy, s => s.UsesOkMarks),
            Name: details.Name,
            TableCount: details.Tables,
            Cancelled: details.Status == GameNightStatusDto.Cancelled,
            ShowNoMarks: Uses(strategy, s => s.UsesNoMarks),
            // #113: the waiting list, and how a Democracy night is presented: as the caller chose, else as the club does.
            WaitingList: waitingList.Where(r => waitingNames.ContainsKey(r.PersonId)).Select(r => ToView(waitingNames[r.PersonId])).ToList(),
            CallerIsWaiting: callerIsWaiting,
            CallerMayWait: callerMayWait,
            NightPresentation: await viewer.PresentationForAsync(caller, settings, ct),
            OfferNightPresentationChoice: settings.OfferNightPresentationChoice,
            // The night's selection mode: Democracy nights rank with Pick, OK and Not for me (board 1d, FR-101-11).
            Mode: nightSettings.Mode));
    }

    /// <summary>Whether the night's table building strategy reads a kind of mark; an unknown or unset one reads them all.</summary>
    private bool Uses(string? strategy, Func<ITableBuildingStrategy, bool> reads) =>
        tableBuilding.All.FirstOrDefault(s => string.Equals(s.Name, strategy, StringComparison.OrdinalIgnoreCase)) is { } s ? reads(s) : true;

    public async Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, Guid night, string name, CancellationToken ct)
    {
        var nightId = await ResolveNightAsync(link, night, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<PersonView>(nightId.Refusal!);
        }

        // Sign-up stays open in the Host call and after Voting closes; a late sign-up has no ballot (FR-001; NM-8).
        var actor = await current.GetPersonIdAsync();
        var added = await addNameOnly.AddAsync(name, actor, Channel.OpenLink, ct);
        if (!added.IsSuccess)
        {
            return Fail<PersonView>(added.Refusal!);
        }

        var registered = await register.RegisterAsync(nightId.Value, added.Value!.Id, actor, Channel.OpenLink, ct);
        return registered.IsSuccess ? ApiResult<PersonView>.Success(ToView(added.Value)) : Fail<PersonView>(registered.Refusal!);
    }

    public async Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid night, Guid personId, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveNightAsync(link, night, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<PersonView>(nightId.Refusal!);
        }

        var person = await people.GetAsync(new PersonId(personId), ct);
        if (person is null)
        {
            return ApiResult<PersonView>.Fail("person-not-found", "We don't know that name.");
        }

        // Sign-up stays open in the Host call and after Voting closes; a late sign-up has no ballot (FR-001; NM-8).
        var registered = await register.RegisterAsync(nightId.Value, person.Id, actor, channel, ct);
        return registered.IsSuccess ? ApiResult<PersonView>.Success(ToView(person)) : Fail<PersonView>(registered.Refusal!);
    }

    public async Task<ApiResult<bool>> WithdrawAsync(string link, Guid night, Guid personId, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveNightAsync(link, night, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<bool>(nightId.Refusal!);
        }

        // A host can't withdraw themself (409 hosting), an organiser included; an organiser can withdraw another host (#113).
        var result = await withdraw.WithdrawAsync(nightId.Value, new PersonId(personId), actor, channel, ct);
        return result.IsSuccess ? ApiResult<bool>.Success(true) : Fail<bool>(result.Refusal!);
    }

    public async Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid night, Guid personId, CancellationToken ct)
    {
        var target = await ResolveNightAsync(link, night, ct);
        if (!target.IsSuccess)
        {
            return Fail<BallotView>(target.Refusal!);
        }

        // Votes are open (FR-032); only editing is limited: an account holder's ballot is edited by them alone.
        var person = await people.GetAsync(new PersonId(personId), ct);
        if (person is null)
        {
            return ApiResult<BallotView>.Fail("person-not-found", "We don't know that name.");
        }

        var ballot = await selection.GetBallotAsync(target.Value, person.Id, ct);
        var view = ToView(person.Id, ballot);
        // Teach answers are the voter's and organisers' only (FR-016d, T170). A name-only member's ballot is
        // edited through the link, so its form needs them; an account holder's are kept to them and organisers.
        if (person.Kind == PersonKindDto.Account && await current.GetPersonIdAsync() is var me && me != person.Id
            && (me is not { } m || await membership.GetRoleAsync(m, ct) != RoleDto.Organiser))
        {
            view = view with { Teach = null };
        }

        // FR-101-12: the member's remembered OK and Not for me marks for games with none on this night, to them alone.
        if (await asking.IsAsync(person.Id))
        {
            var remembered = await selection.GetRememberedMarksAsync(target.Value, person.Id, ct);
            view = view with { RememberedOk = remembered.Ok.Select(g => g.Value).ToList(), RememberedNo = remembered.No.Select(g => g.Value).ToList() };
        }

        return ApiResult<BallotView>.Success(view);
    }

    public async Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid night, Guid personId, BallotInput input, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveNightAsync(link, night, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<BallotView>(nightId.Refusal!);
        }

        // FR-305-9: each person changes only their own picks. Through the link that is the signed-in account itself,
        // or the name this browser remembers; an organiser changes someone's picks through the organiser route.
        if (!await asking.IsAsync(new PersonId(personId)))
        {
            return Fail<BallotView>(Refuse.Forbidden("not-yours", "You can only change your own picks."));
        }

        var result = await rank.CastAsync(
            nightId.Value,
            new PersonId(personId),
            Games(input.Ranks),
            Games(input.Ok),
            Games(input.No),
            actor,
            channel,
            ct,
            TeachAnswers.Parse(input.Teach),
            input.AnyGame);
        return result.IsSuccess ? ApiResult<BallotView>.Success(ToView(result.Value!.PersonId, result.Value)) : Fail<BallotView>(result.Refusal!);
    }

    // The host call through the link: a name-only member nominates as themselves; an account holder's
    // nominations are changed only by them, signed in (FR-003, FR-012).

    public async Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string link, string query, IReadOnlyCollection<string>? gameTypes, string? sort, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        if (!access.IsSuccess)
        {
            return ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(access.Refusal!);
        }

        var hits = await find.SearchAsync(query, ct);
        return hits.IsSuccess
            ? ApiResult<IReadOnlyList<GameSearchHitView>>.Success(GameSearchHitView.Sorted(await ClubInterestView.AddToAsync(collection, GameSearchHitView.OfTypes(hits.Value!.Select(GameSearchHitView.From).ToList(), gameTypes), ct), sort))
            : ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(hits.Refusal!);
    }

    public Task<ApiResult<HostCallView>> GetHostCallAsync(string link, Guid night, Guid personId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, _, _) => hostCall.GetForAsync(n, me, ct), ct);

    public Task<ApiResult<HostCallView>> NominateAsync(string link, Guid night, Guid personId, GameChoiceInput choice, bool preferred, int? minPlayers, int? maxPlayers, int? number, CancellationToken ct) =>
        CancelledSaysSoAsync(link, night, AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.NominateForAsync(n, choice, preferred, minPlayers, maxPlayers, number, me, actor, channel, ct), ct), ct);

    /// <summary>A cancelled night isn't coming up, but someone nominating for it is told that, as a member is, not that it doesn't exist.</summary>
    private async Task<ApiResult<HostCallView>> CancelledSaysSoAsync(string link, Guid night, Task<ApiResult<HostCallView>> nominating, CancellationToken ct)
    {
        var r = await nominating;
        return r.Code == "night-not-found" && (await ResolveLinkAsync(link, ct)).IsSuccess
            && await nights.GetAsync(new GameNightId(night), ct) is { Status: GameNightStatusDto.Cancelled }
            ? ApiResult<HostCallView>.Fail(Refuse.Conflict("night-not-open", "That game night is already closed or cancelled."))
            : r;
    }

    /// <summary>A name-only host changes a game they added that is not on BGG (FR-012d).</summary>
    public Task<ApiResult<HostCallView>> EditGameAsync(string link, Guid night, Guid personId, Guid gameId, OwnGameInput input, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.EditGameForAsync(n, gameId, input, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> WithdrawNominationAsync(string link, Guid night, Guid personId, Guid nominationId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.WithdrawForAsync(n, nominationId, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(string link, Guid night, Guid personId, Guid nominationId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.MarkPreferredForAsync(n, nominationId, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> SetPlayersAsync(string link, Guid night, Guid personId, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.SetPlayersForAsync(n, nominationId, minPlayers, maxPlayers, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> AddExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, int? bggId, string name, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.AddExpansionForAsync(n, nominationId, bggId, name, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, string name, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.RemoveExpansionForAsync(n, nominationId, name, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> SetTableTeachAsync(string link, Guid night, Guid personId, Guid nominationId, bool? on, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.SetTableTeachForAsync(n, nominationId, on, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> SetTeachingAsync(string link, Guid night, Guid personId, Guid nominationId, string teaching, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.SetTeachingForAsync(n, nominationId, teaching, me, actor, channel, ct), ct);

    public Task<ApiResult<HostCallView>> SetTutorialLinkAsync(string link, Guid night, Guid personId, Guid nominationId, string? tutorialLink, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me, actor, channel) => hostCall.SetTutorialLinkForAsync(n, nominationId, tutorialLink, me, actor, channel, ct), ct);

    private async Task<ApiResult<HostCallView>> AsHostAsync(
        string link, Guid night, Guid personId, Func<GameNightId, PersonId, PersonId, Channel, Task<ApiResult<HostCallView>>> action, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var target = await ResolveNightAsync(link, night, ct);

        if (!target.IsSuccess)
        {
            return Fail<HostCallView>(target.Refusal!);
        }

        var person = await people.GetAsync(new PersonId(personId), ct);
        if (person is null)
        {
            return ApiResult<HostCallView>.Fail("person-not-found", "We don't know that name.");
        }

        if (person.Kind == PersonKindDto.Account && channel == Channel.OpenLink)
        {
            return ApiResult<HostCallView>.Fail("account-holder", $"{person.DisplayName.Trim()} has an account, so they need to sign in to change their nominations.");
        }

        // The person signed in acts; with nobody signed in, the person named through the club link does (#54).
        return await action(target.Value, person.Id, actor ?? person.Id, channel);
    }

    /// <summary>A signed-in member changing their own entries acts as themselves; anyone else acts through the club link.</summary>
    private async Task<(PersonId? Actor, Channel Channel)> ActorForAsync(Guid personId)
    {
        var me = await current.GetPersonIdAsync();
        return me is { } m && m.Value == personId ? (m, Channel.SignedIn) : (me, Channel.OpenLink);
    }

    private async Task<Guid?> SignedInAccountAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await people.GetAsync(me, ct) is { Kind: PersonKindDto.Account } p ? p.Id.Value : null;

    /// <summary>The club link gives access to every upcoming night; its default night is the current one. Reset or unknown links are refused.</summary>
    private async Task<Result<LinkAccess>> ResolveLinkAsync(string link, CancellationToken ct) =>
        await clubLink.IsCurrentAsync(link, ct)
            ? Result<LinkAccess>.Ok(new LinkAccess((await nights.GetCurrentAsync(ct))?.Id))
            : Refuse.NotFound("link-invalid", "This link isn't valid any more. Ask an organiser for the club's latest link.");

    /// <summary>The night asked for (any upcoming night) or, with none, the current night.</summary>
    private async Task<Result<GameNightId>> ResolveNightAsync(string link, Guid night, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        if (!access.IsSuccess)
        {
            return access.Refusal!;
        }

        if (night is { } asked)
        {
            return await ComingNightAsync(nights, new GameNightId(asked), ct);
        }

        return access.Value!.DefaultNight is { } current
            ? Result<GameNightId>.Ok(current)
            : Refuse.NotFound("night-not-found", "There is no game night coming up.");
    }

    /// <summary>
    /// A night the club link shows: the current one or any upcoming one, never a past night (its names are for members
    /// only). The Night page and Sheet view (#113) both ask this, so they refuse the same nights.
    /// </summary>
    internal static async Task<Result<GameNightId>> ComingNightAsync(IGameNightQueries nights, GameNightId id, CancellationToken ct) =>
        (await nights.GetCurrentAsync(ct))?.Id == id || (await nights.GetUpcomingAsync(ct)).Any(n => n.Id == id)
            ? Result<GameNightId>.Ok(id)
            : Refuse.NotFound("night-not-found", "That game night isn't coming up.");

    internal static ApiResult<T> Fail<T>(Refusal r) => ApiResult<T>.Fail(r);

    /// <summary>
    /// The name each person on a page is shown by: their "Your name", exactly as stored (rules.md, Your name; #42).
    /// It is unique in the club, so no one needs telling apart.
    /// </summary>
    internal static Func<PersonId, string> ShownNames(IReadOnlyDictionary<PersonId, PersonSummary> names) =>
        id => names.TryGetValue(id, out var p) ? p.DisplayName.Trim() : "?";

    internal static PersonView ToView(PersonSummary p) => new(p.Id.Value, p.DisplayName.Trim(), p.Kind == PersonKindDto.Account);

    internal static GameView ToView(GameDto g) => GameSearchHitView.ToView(g);

    /// <summary>A ballot's games as sent; a list left out holds none.</summary>
    internal static List<GameId> Games(IReadOnlyList<Guid>? ids) => (ids ?? []).Select(g => new GameId(g)).ToList();

    internal static BallotView ToView(PersonId person, BallotDto? b) =>
        new(person.Value,
            b?.Ranks.Select(g => g.Value).ToList() ?? [],
            b?.Ok.Select(g => g.Value).ToList() ?? [],
            b?.No.Select(g => g.Value).ToList() ?? [],
            b is { IsDefault: true } ? null : b?.UpdatedAt,
            TeachAnswers.ToText(b?.Teach),
            b?.IsDefault ?? false,
            Places: b?.Places?.Select(g => g.Value).ToList(),
            AnyGame: b?.AnyGame ?? false);
}
