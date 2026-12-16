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
    OptionRegistry<ITableBuildingStrategy> tableBuilding)
{
    /// <summary>What the club link gives access to: every upcoming night, the current one first.</summary>
    private sealed record LinkAccess(GameNightId? DefaultNight);

    /// <summary>True when the link is the club's current link: a browser that came through it may come back.</summary>
    public Task<bool> IsUsableLinkAsync(string link, CancellationToken ct) => clubLink.IsCurrentAsync(link, ct);

    /// <summary>Every upcoming game night, of every series and one-offs.</summary>
    public async Task<ApiResult<AttendeeNightsView>> GetNightsAsync(string link, CancellationToken ct)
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
                n.Status == GameNightStatusDto.Cancelled));
        }

        var known = await people.GetNameOnlyMembersAsync(ct);
        return ApiResult<AttendeeNightsView>.Success(new AttendeeNightsView(
            settings.Name,
            list,
            known.Select(LinkViews(known)).ToList(),
            await SignedInAccountAsync(ct)));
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
        return added.IsSuccess ? ApiResult<PersonView>.Success(await LinkViewAsync(added.Value!, ct)) : Fail<PersonView>(added.Refusal!);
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
        var nameOnly = await people.GetNameOnlyMembersAsync(ct);

        // Votes are open, as on the sign-up sheet (FR-018, FR-032): everyone sees everyone's picks, first names only.
        var ballots = (await selection.GetBallotsAsync(nightId, ct)).ToDictionary(b => b.PersonId);
        var linkView = LinkViews(names.Values.Concat(nameOnly));
        var First = (PersonId id) => names.TryGetValue(id, out var s) ? linkView(s).Name : "?";
        var hosting = hostIds.ToHashSet();
        var participants = registrations
            .Where(r => names.ContainsKey(r.PersonId))
            .Select(r =>
            {
                var b = ballots.GetValueOrDefault(r.PersonId);
                return new ParticipantView(
                    r.PersonId.Value, First(r.PersonId), names[r.PersonId].Kind == PersonKindDto.Account,
                    b?.Ranks.Select(g => g.Value).ToList() ?? [], b?.Ok.Select(g => g.Value).ToList() ?? [],
                    b?.IsDefault ?? false, hosting.Contains(r.PersonId), b?.No.Select(g => g.Value).ToList() ?? []);
            })
            .ToList();

        var offeredViews = offered
            .Where(o => gameDetails.ContainsKey(o.GameId))
            .Select(o =>
            {
                var g = gameDetails[o.GameId];
                var pickedBy = ballots.Values
                    .Where(b => b.Ranks.Contains(o.GameId) && names.ContainsKey(b.PersonId))
                    .Select(b => new PickerView(First(b.PersonId), b.Ranks.ToList().IndexOf(o.GameId) + 1))
                    .OrderBy(p => p.Position).ThenBy(p => p.FirstName)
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
                    o.Hosts.Any(h => h.Preferred));
            })
            .OrderBy(o => o.Game.Name)
            .ToList();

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
            nameOnly.Select(linkView).ToList(),
            registrations.Where(r => names.ContainsKey(r.PersonId)).Select(r => linkView(names[r.PersonId])).ToList(),
            // The ranks the night opened with (FR-040; T101), not the club's current setting.
            (await selection.GetNightSettingsAsync(nightId, ct)).MaxRanks,
            participants,
            await SignedInAccountAsync(ct),
            await seatingScreen.PublishedTablesAsync(nightId, ct),
            // A night that starts as STV, the strategy it was opened with, shows the OK mark and hides the no mark (FR-016b, T297).
            ShowOkMarks: Uses(details.TableBuilding, s => s.UsesOkMarks),
            Name: details.Name,
            TableCount: details.Tables,
            Cancelled: details.Status == GameNightStatusDto.Cancelled,
            ShowNoMarks: Uses(details.TableBuilding, s => s.UsesNoMarks)));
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
        return registered.IsSuccess ? ApiResult<PersonView>.Success(await NightLinkViewAsync(nightId.Value, added.Value, ct)) : Fail<PersonView>(registered.Refusal!);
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
        return registered.IsSuccess ? ApiResult<PersonView>.Success(await NightLinkViewAsync(nightId.Value, person, ct)) : Fail<PersonView>(registered.Refusal!);
    }

    public async Task<ApiResult<bool>> WithdrawAsync(string link, Guid night, Guid personId, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveNightAsync(link, night, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<bool>(nightId.Refusal!);
        }

        var result = await register.WithdrawAsync(nightId.Value, new PersonId(personId), actor, channel, ct);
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

        var result = await rank.CastAsync(
            nightId.Value,
            new PersonId(personId),
            input.Ranks.Select(g => new GameId(g)).ToList(),
            input.Ok.Select(g => new GameId(g)).ToList(),
            input.No.Select(g => new GameId(g)).ToList(),
            actor,
            channel,
            ct,
            TeachAnswers.Parse(input.Teach));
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
        AsHostAsync(link, night, personId, (n, me) => hostCall.GetForAsync(n, me, ct), ct);

    public Task<ApiResult<HostCallView>> NominateAsync(string link, Guid night, Guid personId, GameChoiceInput choice, bool preferred, int? minPlayers, int? maxPlayers, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.NominateForAsync(n, choice, preferred, minPlayers, maxPlayers, me, ct), ct);

    /// <summary>A name-only host changes a game they added that is not on BGG (FR-012d).</summary>
    public Task<ApiResult<HostCallView>> EditGameAsync(string link, Guid night, Guid personId, Guid gameId, OwnGameInput input, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.EditGameForAsync(n, gameId, input, me, ct), ct);

    public Task<ApiResult<HostCallView>> WithdrawNominationAsync(string link, Guid night, Guid personId, Guid nominationId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.WithdrawForAsync(n, nominationId, me, ct), ct);

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(string link, Guid night, Guid personId, Guid nominationId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.MarkPreferredForAsync(n, nominationId, me, ct), ct);

    public Task<ApiResult<HostCallView>> SetPlayersAsync(string link, Guid night, Guid personId, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.SetPlayersForAsync(n, nominationId, minPlayers, maxPlayers, me, ct), ct);

    public Task<ApiResult<HostCallView>> AddExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, int? bggId, string name, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.AddExpansionForAsync(n, nominationId, bggId, name, me, ct), ct);

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, string name, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.RemoveExpansionForAsync(n, nominationId, name, me, ct), ct);

    public Task<ApiResult<HostCallView>> SetTableTeachAsync(string link, Guid night, Guid personId, Guid nominationId, bool? on, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.SetTableTeachForAsync(n, nominationId, on, me, ct), ct);

    public Task<ApiResult<HostCallView>> SetTeachingAsync(string link, Guid night, Guid personId, Guid nominationId, string teaching, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.SetTeachingForAsync(n, nominationId, teaching, me, ct), ct);

    public Task<ApiResult<HostCallView>> SetTutorialLinkAsync(string link, Guid night, Guid personId, Guid nominationId, string? tutorialLink, CancellationToken ct) =>
        AsHostAsync(link, night, personId, (n, me) => hostCall.SetTutorialLinkForAsync(n, nominationId, tutorialLink, me, ct), ct);

    private async Task<ApiResult<HostCallView>> AsHostAsync(
        string link, Guid night, Guid personId, Func<GameNightId, PersonId, Task<ApiResult<HostCallView>>> action, CancellationToken ct)
    {
        var (_, channel) = await ActorForAsync(personId);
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
            return ApiResult<HostCallView>.Fail("account-holder", $"{(await NightLinkViewAsync(target.Value, person, ct)).Name} has an account, so they need to sign in to change their nominations.");
        }

        return await action(target.Value, person.Id);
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
            var id = new GameNightId(asked);
            if (access.Value!.DefaultNight != id && (await nights.GetUpcomingAsync(ct)).All(n => n.Id != id))
            {
                return Refuse.NotFound("night-not-found", "That game night isn't coming up.");
            }

            return Result<GameNightId>.Ok(id);
        }

        return access.Value!.DefaultNight is { } current
            ? Result<GameNightId>.Ok(current)
            : Refuse.NotFound("night-not-found", "There is no game night coming up.");
    }
    internal static ApiResult<T> Fail<T>(Refusal r) => ApiResult<T>.Fail(r);

    internal static string FirstName(string displayName) => displayName.Split(' ', 2)[0];

    /// <summary>
    /// The short name of each person on a page: their first name, with their surname's initial ("Bella K.") when
    /// someone else on the same page has the same first name (UX-0007); where that initial is shared too, enough of the
    /// surname to tell them apart ("Bella Ki.", #42). Someone with no surname stays as they are.
    /// </summary>
    internal static Func<PersonId, string> ShortNames(IReadOnlyDictionary<PersonId, PersonSummary> names)
    {
        static string[] Parts(PersonSummary p) => p.DisplayName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var byFirst = names.Values
            .GroupBy(p => FirstName(p.DisplayName.Trim()), StringComparer.CurrentCultureIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(Parts).ToList(), StringComparer.CurrentCultureIgnoreCase);
        return p =>
        {
            if (!names.TryGetValue(p, out var x))
            {
                return "?";
            }

            var parts = Parts(x);
            if (parts.Length < 2)
            {
                return FirstName(x.DisplayName.Trim());
            }

            var surname = parts[^1];
            var others = byFirst[parts[0]]
                .Where(o => !string.Equals(string.Join(' ', o), string.Join(' ', parts), StringComparison.CurrentCultureIgnoreCase))
                .ToList();
            if (others.Count == 0)
            {
                return parts[0];
            }

            var rivals = others.Where(o => o.Length > 1).Select(o => o[^1]).ToList();
            var length = 1;
            while (length < surname.Length && rivals.Any(r => r.StartsWith(surname[..length], StringComparison.CurrentCultureIgnoreCase)))
            {
                length++;
            }

            var shown = char.ToUpperInvariant(surname[0]) + surname[1..length];
            if (length == surname.Length && parts.Length > 2 && rivals.Any(r => string.Equals(r, surname, StringComparison.CurrentCultureIgnoreCase)))
            {
                // Same first name and surname, told apart by a middle name's initial ("Anna J. Smith" beside "Anna Smith").
                var middle = string.Join(' ', parts[1..^1].Select(m => char.ToUpperInvariant(m[0]) + "."));
                return $"{parts[0]} {middle} {shown}";
            }

            return length == surname.Length ? $"{parts[0]} {shown}" : $"{parts[0]} {shown}.";
        };
    }

    internal static PersonView ToView(PersonSummary p) => new(p.Id.Value, p.DisplayName, p.Kind == PersonKindDto.Account);

    /// <summary>
    /// The people a club-link page shows, by short name over everyone on that page (rules.md, First names; #42), so one
    /// person reads the same in every list on it and no full name reaches someone holding only the link.
    /// </summary>
    private static Func<PersonSummary, PersonView> LinkViews(IEnumerable<PersonSummary> page)
    {
        var all = page.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
        var shortName = ShortNames(all);
        return p => new PersonView(p.Id.Value, all.ContainsKey(p.Id) ? shortName(p.Id) : FirstName(p.DisplayName.Trim()), p.Kind == PersonKindDto.Account);
    }

    /// <summary>One person returned to the club link, named as the "Pick your name" list names them.</summary>
    private async Task<PersonView> LinkViewAsync(PersonSummary p, CancellationToken ct) =>
        LinkViews((await people.GetNameOnlyMembersAsync(ct)).Append(p))(p);

    /// <summary>The short name the night page shows for this person: told apart from everyone that page names (its people, hosts and name-only members).</summary>
    private async Task<PersonView> NightLinkViewAsync(GameNightId nightId, PersonSummary p, CancellationToken ct)
    {
        var registrations = await nights.GetRegistrationsAsync(nightId, ct);
        var hostIds = (await selection.GetOfferedGamesAsync(nightId, ct)).SelectMany(o => o.Hosts.Select(h => h.Host));
        var names = await people.GetManyAsync(registrations.Select(r => r.PersonId).Concat(hostIds), ct);
        return LinkViews(names.Values.Concat(await people.GetNameOnlyMembersAsync(ct)).Append(p))(p);
    }

    internal static GameView ToView(GameDto g) => GameSearchHitView.ToView(g);

    private static BallotView ToView(PersonId person, BallotDto? b) =>
        new(person.Value,
            b?.Ranks.Select(g => g.Value).ToList() ?? [],
            b?.Ok.Select(g => g.Value).ToList() ?? [],
            b?.No.Select(g => g.Value).ToList() ?? [],
            b is { IsDefault: true } ? null : b?.UpdatedAt,
            TeachAnswers.ToText(b?.Teach),
            b?.IsDefault ?? false);
}
