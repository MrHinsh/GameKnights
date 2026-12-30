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
    ScreenAreas areas,
    GameKnights.Api.Auth.MemberAsking asking)
{
    /// <summary>True when the link is the club's current link: a browser that came through it may come back.</summary>
    public Task<bool> IsUsableLinkAsync(string link, CancellationToken ct) => clubLink.IsCurrentAsync(link, ct);

    /// <summary>
    /// Every upcoming game night, of every series and one-offs. No list of names (FR-314-2): joining finds a name
    /// through <see cref="NameSuggestScreen"/>; <paramref name="you"/> gives back the viewer's own name alone.
    /// </summary>
    public async Task<ApiResult<AttendeeNightsView>> GetNightsAsync(string link, Guid? you, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        if (!access.IsSuccess)
        {
            return Fail<AttendeeNightsView>(access.Refusal!);
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var upcoming = await nights.GetUpcomingAsync(ct);
        var ids = upcoming.Select(n => n.Id).ToList();
        var phases = await selection.GetPhasesAsync(ids, ct);
        var registrations = await nights.GetRegistrationsAsync(ids, ct);
        var waiting = await nights.GetWaitingListAsync(ids, ct);
        var list = upcoming.Select(n => ToView(n, phases[n.Id], registrations[n.Id]) with
        {
            WaitingList = waiting[n.Id].Select(r => r.PersonId.Value).ToList(),
        }).ToList();

        var asker = await AskerAsync(you, ct);
        return ApiResult<AttendeeNightsView>.Success(new AttendeeNightsView(
            settings.Name,
            list,
            await SignedInAccountAsync(ct),
            asker is null ? null : ToView(asker)));
    }

    /// <summary>Whether the link is current, and the viewer's own name alone.</summary>
    public async Task<ApiResult<MyNameView>> GetMyNameAsync(string link, Guid? you, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        return access.IsSuccess
            ? ApiResult<MyNameView>.Success(new MyNameView(await AskerAsync(you, ct) is { } asker ? ToView(asker) : null))
            : Fail<MyNameView>(access.Refusal!);
    }

    /// <summary>A night's published tables, with the one the viewer hosts or sits at.</summary>
    public async Task<ApiResult<NightTablesView>> GetTablesAsync(string link, Guid night, Guid? you, CancellationToken ct)
    {
        var target = await ResolveNightAsync(link, night, ct);
        if (!target.IsSuccess)
        {
            return Fail<NightTablesView>(target.Refusal!);
        }

        var details = target.Value!;
        var shown = await seatingScreen.PublishedTablesAsync(details.Id, ct);
        // By who they are, not by name: a name typed before it was claimed gives the account it went to.
        var mine = shown is not null && await AskerAsync(you, ct) is { } asker
            ? await seating.GetTableOfAsync(details.Id, asker.Id, ct)
            : null;
        return ApiResult<NightTablesView>.Success(new NightTablesView(
            details.Date, details.StartTime, details.Venue, shown, mine is null ? null : shown!.First(t => t.TableNo == mine.TableNo)));
    }

    /// <summary>
    /// The person an id names, only when it is this browser's own remembered attendee or the signed-in member: an id
    /// alone never looks up someone else's name (FR-314-2).
    /// </summary>
    private async Task<PersonSummary?> AskerAsync(Guid? you, CancellationToken ct) =>
        you is { } id && await asking.IsAsync(new PersonId(id)) ? await people.GetAsync(new PersonId(id), ct) : null;

    /// <summary>What both lists of upcoming nights give of a night: its own details, its phases and who is coming.</summary>
    internal static AttendeeNightView ToView(GameNightDto n, IReadOnlyList<PhaseDto> phases, IReadOnlyList<RegistrationDto> coming) => new(
        n.Id.Value, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Capacity, coming.Count,
        phases.Select(p => new PhaseView(p.Kind.ToString(), p.OpensAt, p.ClosesAt, p.State.ToString(), p.Purpose)).ToList(),
        coming.Select(r => r.PersonId.Value).ToList(),
        Name: n.Name,
        Cancelled: n.Status == GameNightStatusDto.Cancelled);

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

    /// <summary>
    /// One night in full, with the parts asked for (<see cref="NightParts"/>) and no others read. With <paramref name="openAs"/>
    /// it opens the night: guided, with its waiting list; or as the whole night, its heading alone and nothing else read.
    /// </summary>
    public async Task<ApiResult<OpenLinkView>> GetAsync(string link, Guid night, NightParts parts, string? openAs, CancellationToken ct)
    {
        var target = await ResolveNightAsync(link, night, ct);
        if (!target.IsSuccess)
        {
            return Fail<OpenLinkView>(target.Refusal!);
        }

        var details = target.Value!;
        var nightId = details.Id;
        var settings = await membership.GetClubSettingsAsync(ct);
        var phases = await selection.GetPhasesAsync(nightId, ct);
        var nightSettings = await selection.GetNightSettingsAsync(nightId, ct);
        NightPresentation? opensAs = null;
        int? publishedTables = null;
        if (openAs is not null)
        {
            // Only a night whose mode brings its own view can open in it. The caller's own choice, else the club's, is read only when the answer turns on it.
            var hasOwnView = areas.For(ScreenAreas.NightView, nightSettings.Mode) is not null;
            var own = hasOwnView && NightPresentationName.Parse(openAs) is null
                ? await viewer.PresentationForAsync(await viewer.CallerAsync(ct), settings, ct)
                : (NightPresentation?)null;
            opensAs = hasOwnView && NightPresentationRules.OpensWholeNight(openAs, own) ? NightPresentation.WholeNight : NightPresentation.Guided;
            publishedTables = await seating.CountPublishedTablesAsync(nightId, ct);
            parts = parts with { IncludeWaitingList = opensAs == NightPresentation.Guided };
        }

        // The heading, and nothing of who is coming, their picks or the games: null, so left out of the answer.
        var heading = new OpenLinkView(
            nightId.Value,
            settings.Name,
            details.Date,
            details.StartTime,
            details.ClosingTime,
            details.Venue,
            details.Capacity,
            Registered: null,
            phases.Select(p => new PhaseView(p.Kind.ToString(), p.OpensAt, p.ClosesAt, p.State.ToString(), p.Purpose)).ToList(),
            OfferedGames: null,
            RegisteredPeople: null,
            // The ranks the night opened with (FR-040; T101), not the club's current setting.
            nightSettings.MaxRanks,
            Participants: null,
            await SignedInAccountAsync(ct),
            Name: details.Name,
            TableCount: details.Tables,
            Cancelled: details.Status == GameNightStatusDto.Cancelled,
            OfferNightPresentationChoice: settings.OfferNightPresentationChoice,
            // The mode the night runs, from its snapshot, says how My picks fills places: in order, or with 1st, 2nd and 3rd buttons (board 1d, FR-101-11).
            Mode: nightSettings.Mode,
            PicksFillInOrder: selection.SelectionModeOf(nightSettings).PicksFillInOrder,
            OpensAs: opensAs,
            PublishedTableCount: publishedTables);
        if (opensAs == NightPresentation.WholeNight)
        {
            return ApiResult<OpenLinkView>.Success(heading);
        }

        var offered = await selection.GetOfferedGamesAsync(nightId, ct);
        var gameDetails = await games.GetManyAsync(offered.Select(o => o.GameId), ct);
        var registrations = await nights.GetRegistrationsAsync(nightId, ct);
        var hostIds = offered.SelectMany(o => o.Hosts.Select(h => h.Host));
        var names = await people.GetManyAsync(registrations.Select(r => r.PersonId).Concat(hostIds), ct);
        var caller = parts.IncludeWaitingList == true || parts.IncludeNightPresentation == true ? await viewer.CallerAsync(ct) : null;
        var waiting = parts.IncludeWaitingList == true ? await WaitingAsync(details, registrations, caller, ct) : default;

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
                    b?.IsDefault ?? false, hosting.Contains(r.PersonId), b?.No.Select(g => g.Value).ToList() ?? [], b?.Places?.Select(g => g.Value).ToList(), b?.AnyGame ?? false,
                    b?.PreferredComplexity?.ToString(), SavedAt(b));
            })
            .ToList();

        var strategy = parts.IncludeShownMarks == true ? await seating.GetNightTableBuildingAsync(nightId, ct) : null;
        return ApiResult<OpenLinkView>.Success(heading with
        {
            Registered = registrations.Count,
            OfferedGames = OfferedViews(details, settings, offered, gameDetails, ballots.Values, names),
            RegisteredPeople = registrations.Where(r => names.ContainsKey(r.PersonId)).Select(r => linkView(names[r.PersonId])).ToList(),
            Participants = participants,
            Tables = parts.IncludeTables == true ? await seatingScreen.PublishedTablesAsync(nightId, ct) : null,
            // A night that starts as STV, the strategy Seating fixed when it opened (#117, FR-006), shows the OK mark and hides the no mark (FR-016b, T297).
            ShowOkMarks = parts.IncludeShownMarks == true ? Uses(strategy, s => s.UsesOkMarks) : null,
            ShowNoMarks = parts.IncludeShownMarks == true ? Uses(strategy, s => s.UsesNoMarks) : null,
            WaitingList = waiting.List,
            CallerIsWaiting = waiting.CallerIsWaiting,
            CallerMayWait = waiting.CallerMayWait,
            // How a Democracy night is presented (#113): as the caller chose, else as the club does.
            NightPresentation = parts.IncludeNightPresentation == true ? await viewer.PresentationForAsync(caller, settings, ct) : null,
        });
    }

    /// <summary>
    /// A night's offered games alone, narrowed by the game-list filters (FR-312-2) and the shared search, for the signed-in
    /// person; "hide what I've picked" leaves out only their own ranked picks.
    /// </summary>
    public async Task<ApiResult<OfferedGamesView>> GetOfferedGamesAsync(PersonId me, Guid night, OfferedGameListFilter filter, string? search, CancellationToken ct)
    {
        var target = await ComingNightAsync(nights, new GameNightId(night), ct);
        if (!target.IsSuccess)
        {
            return Fail<OfferedGamesView>(target.Refusal!);
        }

        var details = target.Value!;
        var offered = await selection.GetOfferedGamesAsync(details.Id, ct);
        var ballots = await selection.GetBallotsAsync(details.Id, ct);
        var names = await people.GetManyAsync(
            offered.SelectMany(o => o.Hosts.Select(h => h.Host)).Concat(ballots.Where(b => b.Ranks.Count > 0).Select(b => b.PersonId)), ct);
        var all = OfferedViews(
            details, await membership.GetClubSettingsAsync(ct), offered, await games.GetManyAsync(offered.Select(o => o.GameId), ct), ballots, names);
        var mine = ballots.FirstOrDefault(b => b.PersonId == me)?.Ranks.Select(g => g.Value).ToList();
        var shown = (filter.Finder with { Search = search, Sort = OfferedGameFinder.ByName }).Apply(all, mine);
        var phases = await selection.GetPhasesAsync(details.Id, ct);
        var strategy = await seating.GetNightTableBuildingAsync(details.Id, ct);
        return ApiResult<OfferedGamesView>.Success(new OfferedGamesView(
            details.Id.Value, details.Date,
            phases.Any(p => p.Purpose == PhasePurpose.Voting && p.State == PhaseStateDto.Open),
            (await selection.GetNightSettingsAsync(details.Id, ct)).MaxRanks,
            Uses(strategy, s => s.UsesOkMarks), Uses(strategy, s => s.UsesNoMarks),
            all.Count, shown));
    }

    /// <summary>What can be picked on a night: how many places a ballot has, the night's mode, whether My picks fills places in order and the offered games by name. Nobody's picks are read.</summary>
    public async Task<ApiResult<OfferedGamesToPickView>> GetOfferedGamesToPickAsync(Guid night, CancellationToken ct)
    {
        var target = await ComingNightAsync(nights, new GameNightId(night), ct);
        if (!target.IsSuccess)
        {
            return Fail<OfferedGamesToPickView>(target.Refusal!);
        }

        var id = target.Value!.Id;
        var names = await games.GetNamesAsync((await selection.GetOfferedGamesAsync(id, ct)).Select(o => o.GameId), ct);
        var settings = await selection.GetNightSettingsAsync(id, ct);
        return ApiResult<OfferedGamesToPickView>.Success(new OfferedGamesToPickView(
            settings.MaxRanks, settings.Mode, selection.SelectionModeOf(settings).PicksFillInOrder,
            names.Select(g => new OfferedGamesToPickView.Game(g.Key.Value, g.Value)).OrderBy(g => g.Name).ToList()));
    }

    /// <summary>The offered games by name, each with its hosts by "Your name", who picked it and whether it fits the night.</summary>
    private List<OfferedGameView> OfferedViews(
        GameNightDto details, ClubSettingsDto settings, IReadOnlyList<OfferedGameDto> offered, IReadOnlyDictionary<GameId, GameDto> gameDetails,
        IReadOnlyCollection<BallotDto> ballots, IReadOnlyDictionary<PersonId, PersonSummary> names)
    {
        var First = ShownNames(names);
        var picks = ballots.Select(b => (
            Name: names.ContainsKey(b.PersonId) ? First(b.PersonId) : null, Places: (IReadOnlyList<Guid>)(b.Places ?? b.Ranks).Select(g => g.Value).ToList())).ToList();
        return offered
            .Where(o => gameDetails.ContainsKey(o.GameId))
            .Select(o =>
            {
                var g = gameDetails[o.GameId];
                var (rankedCount, pickedBy) = SavedBallots.WhoPicked(picks, o.GameId.Value);
                return new OfferedGameView(
                    ToView(g),
                    o.Hosts.Select(h => First(h.Host) is var n && n != "?" ? n : "a host").ToList(),
                    rankedCount,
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
                    o.Hosts.Select(h => new NightNomination(h.NominationId, First(h.Host) is var n && n != "?" ? n : "a host", h.Number, h.Host.Value)).ToList());
            })
            .OrderBy(o => o.Game.Name)
            .ToList();
    }

    /// <summary>The waiting list (#113), in join order, whether the caller is on it, and whether they may join it.</summary>
    private async Task<(IReadOnlyList<PersonView>? List, bool? CallerIsWaiting, bool? CallerMayWait)> WaitingAsync(
        GameNightDto night, IReadOnlyList<RegistrationDto> registrations, PersonId? caller, CancellationToken ct)
    {
        var list = await nights.GetWaitingListAsync(night.Id, ct);
        var names = await people.GetManyAsync(list.Select(r => r.PersonId), ct);
        var isWaiting = caller is { } c && list.Any(r => r.PersonId == c);
        var mayWait = NightPlaceRules.MustWaitForPlace(night.Capacity, registrations.Count, list.Count) && night.Status == GameNightStatusDto.Open && !isWaiting && (caller is null || registrations.All(r => r.PersonId != caller));
        return (list.Where(r => names.ContainsKey(r.PersonId)).Select(r => ToView(names[r.PersonId])).ToList(), isWaiting, mayWait);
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

        var registered = await register.RegisterAsync(nightId.Value!.Id, added.Value!.Id, actor, Channel.OpenLink, ct);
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
        var registered = await register.RegisterAsync(nightId.Value!.Id, person.Id, actor, channel, ct);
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
        var result = await withdraw.WithdrawAsync(nightId.Value!.Id, new PersonId(personId), actor, channel, ct);
        return result.IsSuccess ? ApiResult<bool>.Success(true) : Fail<bool>(result.Refusal!);
    }

    public async Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid night, Guid personId, bool includeRemembered, CancellationToken ct)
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

        var ballot = await selection.GetBallotAsync(target.Value!.Id, person.Id, ct);
        var view = ToView(person.Id, ballot);
        // Teach answers are the voter's and organisers' only (FR-016d, T170). A name-only member's ballot is
        // edited through the link, so its form needs them; an account holder's are kept to them and organisers.
        if (person.Kind == PersonKindDto.Account && await current.GetPersonIdAsync() is var me && me != person.Id
            && (me is not { } m || await membership.GetRoleAsync(m, ct) != RoleDto.Organiser))
        {
            view = view with { Teach = null };
        }

        // FR-101-12: the member's remembered OK and Not for me marks for games with none on this night, to them alone.
        if (includeRemembered && await asking.IsAsync(person.Id))
        {
            var remembered = await selection.GetRememberedMarksAsync(target.Value!.Id, person.Id, ct);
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

        var (complexity, unknown) = PreferredComplexities.Read(input.PreferredComplexity);
        if (unknown is not null)
        {
            return Fail<BallotView>(unknown);
        }

        var result = await rank.CastAsync(
            nightId.Value!.Id,
            new PersonId(personId),
            Games(input.Ranks),
            Games(input.Ok),
            Games(input.No),
            actor,
            channel,
            ct,
            TeachAnswers.Parse(input.Teach),
            input.AnyGame,
            complexity);
        return result.IsSuccess ? ApiResult<BallotView>.Success(ToView(result.Value!.PersonId, result.Value)) : Fail<BallotView>(result.Refusal!);
    }

    // The host call through the link: a name-only member nominates as themselves; an account holder's
    // nominations are changed only by them, signed in (FR-003, FR-012).

    public async Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string link, string query, IReadOnlyCollection<string>? gameTypes, string? sort, bool clubGamesOnly, bool otherBggGamesOnly, CancellationToken ct)
    {
        // A search is for no night, so none is loaded.
        if (!await clubLink.IsCurrentAsync(link, ct))
        {
            return ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(LinkInvalid);
        }

        var hits = await find.SearchAsync(query, clubGamesOnly, otherBggGamesOnly, ct);
        return hits.IsSuccess
            ? ApiResult<IReadOnlyList<GameSearchHitView>>.Success(GameSearchHitView.Sorted(await ClubInterestView.AddToAsync(collection, GameSearchHitView.OfTypes(hits.Value!.Select(GameSearchHitView.From).ToList(), gameTypes), ct), sort))
            : ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(hits.Refusal!);
    }

    public Task<ApiResult<HostCallView>> GetHostCallAsync(string link, Guid night, Guid personId, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.GetForAsync(n, by, ct), ct);

    public Task<ApiResult<HostCallView>> NominateAsync(string link, Guid night, Guid personId, GameChoiceInput choice, bool preferred, int? minPlayers, int? maxPlayers, int? number, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.NominateForAsync(n, choice, preferred, minPlayers, maxPlayers, number, by, ct), ct);

    /// <summary>A name-only host changes a game they added that is not on BGG (FR-012d).</summary>
    public Task<ApiResult<HostCallView>> EditGameAsync(string link, Guid night, Guid personId, Guid gameId, OwnGameInput input, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.EditGameForAsync(n, gameId, input, by, ct), ct);

    public Task<ApiResult<HostCallView>> WithdrawNominationAsync(string link, Guid night, Guid personId, Guid nominationId, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.WithdrawForAsync(n, nominationId, by, ct), ct);

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(string link, Guid night, Guid personId, Guid nominationId, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.MarkPreferredForAsync(n, nominationId, by, ct), ct);

    public Task<ApiResult<HostCallView>> SetPlayersAsync(string link, Guid night, Guid personId, Guid nominationId, int minPlayers, int maxPlayers, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.SetPlayersForAsync(n, nominationId, minPlayers, maxPlayers, by, ct), ct);

    public Task<ApiResult<HostCallView>> AddExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, int? bggId, string name, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.AddExpansionForAsync(n, nominationId, bggId, name, by, ct), ct);

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, string name, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.RemoveExpansionForAsync(n, nominationId, name, by, ct), ct);

    public Task<ApiResult<HostCallView>> SetTableTeachAsync(string link, Guid night, Guid personId, Guid nominationId, bool? on, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.SetTableTeachForAsync(n, nominationId, on, by, ct), ct);

    public Task<ApiResult<HostCallView>> SetTeachingAsync(string link, Guid night, Guid personId, Guid nominationId, string teaching, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.SetTeachingForAsync(n, nominationId, teaching, by, ct), ct);

    public Task<ApiResult<HostCallView>> SetTutorialLinkAsync(string link, Guid night, Guid personId, Guid nominationId, string? tutorialLink, bool includePoints, CancellationToken ct) =>
        AsHostAsync(link, night, personId, includePoints, (n, by) => hostCall.SetTutorialLinkForAsync(n, nominationId, tutorialLink, by, ct), ct);

    private async Task<ApiResult<HostCallView>> AsHostAsync(
        string link, Guid night, Guid personId, bool includePoints, Func<GameNightId, HostCallRequest, Task<ApiResult<HostCallView>>> action, CancellationToken ct)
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
        return await action(target.Value!.Id, new HostCallRequest(person.Id, actor ?? person.Id, channel, includePoints));
    }

    /// <summary>A signed-in member changing their own entries acts as themselves; anyone else acts through the club link.</summary>
    private async Task<(PersonId? Actor, Channel Channel)> ActorForAsync(Guid personId)
    {
        var me = await current.GetPersonIdAsync();
        return me is { } m && m.Value == personId ? (m, Channel.SignedIn) : (me, Channel.OpenLink);
    }

    private async Task<Guid?> SignedInAccountAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await people.GetAsync(me, ct) is { Kind: PersonKindDto.Account } p ? p.Id.Value : null;

    private static readonly Refusal LinkInvalid =
        Refuse.NotFound("link-invalid", "This link isn't valid any more. Ask an organiser for the club's latest link.");

    /// <summary>The club link gives access to every upcoming night. Reset or unknown links are refused.</summary>
    private async Task<Result<bool>> ResolveLinkAsync(string link, CancellationToken ct) =>
        await clubLink.IsCurrentAsync(link, ct) ? Result<bool>.Ok(true) : LinkInvalid;

    /// <summary>The night asked for, any upcoming night.</summary>
    private async Task<Result<GameNightDto>> ResolveNightAsync(string link, Guid night, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        return access.IsSuccess ? await ComingNightAsync(nights, new GameNightId(night), ct) : access.Refusal!;
    }

    /// <summary>
    /// A night the club link shows: any upcoming one, never a past night (its names are for members
    /// only). The Night page and Sheet view (#113) both ask this, so they refuse the same nights.
    /// </summary>
    internal static async Task<Result<GameNightDto>> ComingNightAsync(IGameNightQueries nights, GameNightId id, CancellationToken ct) =>
        await nights.GetUpcomingNightAsync(id, ct) is { } night
            ? Result<GameNightDto>.Ok(night)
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

    /// <summary>When a ballot was saved; a host's own games standing in for them never were.</summary>
    internal static DateTimeOffset? SavedAt(BallotDto? b) => b is { IsDefault: false } ? b.UpdatedAt : null;

    internal static BallotView ToView(PersonId person, BallotDto? b) =>
        new(person.Value,
            b?.Ranks.Select(g => g.Value).ToList() ?? [],
            b?.Ok.Select(g => g.Value).ToList() ?? [],
            b?.No.Select(g => g.Value).ToList() ?? [],
            SavedAt(b),
            TeachAnswers.ToText(b?.Teach),
            b?.IsDefault ?? false,
            Places: b?.Places?.Select(g => g.Value).ToList(),
            AnyGame: b?.AnyGame ?? false,
            PreferredComplexity: b?.PreferredComplexity?.ToString());
}
