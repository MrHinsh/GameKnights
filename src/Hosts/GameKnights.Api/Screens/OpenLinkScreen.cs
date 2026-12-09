using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Api.Screens;

/// <summary>
/// The club's link as the full attendee system, with no account: an open link (or the invite link)
/// shows every upcoming game night, and anyone with it can register a name, rank games, offer to host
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
    IInvitations invitations,
    IFindAGame find,
    HostCallScreen hostCall,
    CurrentMember current)
{
    /// <summary>What a link gives access to: its own night (an open link) or the current one (the invite).</summary>
    private sealed record LinkAccess(GameNightId? DefaultNight, bool Closed, bool IsInvite);

    /// <summary>True when the link works and is not closed: a browser that came through it may come back.</summary>
    public async Task<bool> IsUsableLinkAsync(string link, CancellationToken ct) =>
        await ResolveLinkAsync(link, ct) is { IsSuccess: true } r && !r.Value!.Closed;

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
                registrations.Select(r => r.PersonId.Value).ToList()));
        }

        return ApiResult<AttendeeNightsView>.Success(new AttendeeNightsView(
            settings.Name,
            access.Value!.IsInvite,
            access.Value.Closed,
            list,
            (await people.GetNameOnlyMembersAsync(ct)).Select(ToView).ToList(),
            await SignedInAccountAsync(ct)));
    }

    /// <summary>Join through the link as a name-only member, without registering for a night.</summary>
    public async Task<ApiResult<PersonView>> AddNameAsync(string link, string name, CancellationToken ct)
    {
        var access = await ResolveWritableAsync(link, null, Channel.OpenLink, ct);
        if (!access.IsSuccess && access.Refusal!.Code != "night-not-found")
        {
            return Fail<PersonView>(access.Refusal!);
        }

        var added = await addNameOnly.AddAsync(name, await current.GetPersonIdAsync(), Channel.OpenLink, ct);
        return added.IsSuccess ? ApiResult<PersonView>.Success(ToView(added.Value!)) : Fail<PersonView>(added.Refusal!);
    }

    public async Task<ApiResult<OpenLinkView>> GetAsync(string link, CancellationToken ct) => await GetAsync(link, null, ct);

    public async Task<ApiResult<OpenLinkView>> GetAsync(string link, Guid? night, CancellationToken ct)
    {
        var target = await ResolveNightAsync(link, night, ct);
        if (!target.IsSuccess)
        {
            return Fail<OpenLinkView>(target.Refusal!);
        }

        var (nightId, closed) = target.Value;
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
        string First(PersonId p) => names.TryGetValue(p, out var x) ? FirstName(x.DisplayName) : "?";
        var participants = registrations
            .Where(r => names.ContainsKey(r.PersonId))
            .Select(r =>
            {
                var b = ballots.GetValueOrDefault(r.PersonId);
                return new ParticipantView(
                    r.PersonId.Value, First(r.PersonId), names[r.PersonId].Kind == PersonKindDto.Account,
                    b?.Ranks.Select(g => g.Value).ToList() ?? [], b?.Ok.Select(g => g.Value).ToList() ?? []);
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
                    games.FitsTheNight(g, settings.TeachAllowanceMinutes, details.StartTime, details.ClosingTime),
                    pickedBy,
                    // The host's expansions and player range (FR-037); several hosts: all their expansions, the widest range.
                    o.Hosts.SelectMany(h => h.Expansions).Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    o.Hosts.Count == 0 ? null : o.Hosts.Min(h => h.MinPlayers),
                    o.Hosts.Count == 0 ? null : o.Hosts.Max(h => h.MaxPlayers));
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
            closed,
            phases.Select(p => new PhaseView(p.Kind.ToString(), p.OpensAt, p.ClosesAt, p.State.ToString())).ToList(),
            offeredViews,
            nameOnly.Select(ToView).ToList(),
            registrations.Where(r => names.ContainsKey(r.PersonId)).Select(r => ToView(names[r.PersonId])).ToList(),
            settings.MaxRanks,
            participants,
            await SignedInAccountAsync(ct)));
    }

    public Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, string name, CancellationToken ct) =>
        RegisterNewNameAsync(link, null, name, ct);

    public async Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, Guid? night, string name, CancellationToken ct)
    {
        var nightId = await ResolveWritableAsync(link, night, Channel.OpenLink, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<PersonView>(nightId.Refusal!);
        }

        var actor = await current.GetPersonIdAsync();
        var added = await addNameOnly.AddAsync(name, actor, Channel.OpenLink, ct);
        if (!added.IsSuccess)
        {
            return Fail<PersonView>(added.Refusal!);
        }

        var registered = await register.RegisterAsync(nightId.Value, added.Value!.Id, actor, Channel.OpenLink, ct);
        return registered.IsSuccess ? ApiResult<PersonView>.Success(ToView(added.Value)) : Fail<PersonView>(registered.Refusal!);
    }

    public Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid personId, CancellationToken ct) =>
        RegisterExistingAsync(link, null, personId, ct);

    public async Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid? night, Guid personId, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveWritableAsync(link, night, channel, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<PersonView>(nightId.Refusal!);
        }

        var person = await people.GetAsync(new PersonId(personId), ct);
        if (person is null)
        {
            return ApiResult<PersonView>.Fail("person-not-found", "We don't know that name.");
        }

        var registered = await register.RegisterAsync(nightId.Value, person.Id, actor, channel, ct);
        return registered.IsSuccess ? ApiResult<PersonView>.Success(ToView(person)) : Fail<PersonView>(registered.Refusal!);
    }

    public Task<ApiResult<bool>> WithdrawAsync(string link, Guid personId, CancellationToken ct) => WithdrawAsync(link, null, personId, ct);

    public async Task<ApiResult<bool>> WithdrawAsync(string link, Guid? night, Guid personId, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveWritableAsync(link, night, channel, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<bool>(nightId.Refusal!);
        }

        var result = await register.WithdrawAsync(nightId.Value, new PersonId(personId), actor, channel, ct);
        return result.IsSuccess ? ApiResult<bool>.Success(true) : Fail<bool>(result.Refusal!);
    }

    public Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid personId, CancellationToken ct) => GetBallotAsync(link, null, personId, ct);

    public async Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid? night, Guid personId, CancellationToken ct)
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

        var ballot = await selection.GetBallotAsync(target.Value.Night, person.Id, ct);
        return ApiResult<BallotView>.Success(ToView(person.Id, ballot));
    }

    public Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid personId, BallotInput input, CancellationToken ct) =>
        SaveBallotAsync(link, null, personId, input, ct);

    public async Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid? night, Guid personId, BallotInput input, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveWritableAsync(link, night, channel, ct);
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
            ct);
        return result.IsSuccess ? ApiResult<BallotView>.Success(ToView(result.Value!.PersonId, result.Value)) : Fail<BallotView>(result.Refusal!);
    }

    // The host call through the link: a name-only member nominates as themselves; an account holder's
    // nominations are changed only by them, signed in (FR-003, FR-012).

    public async Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string link, string query, CancellationToken ct)
    {
        var access = await ResolveLinkAsync(link, ct);
        if (!access.IsSuccess)
        {
            return ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(access.Refusal!.Code, access.Refusal.Message);
        }

        var hits = await find.SearchAsync(query, ct);
        return hits.IsSuccess
            ? ApiResult<IReadOnlyList<GameSearchHitView>>.Success(hits.Value!.Select(h => new GameSearchHitView(h.BggId, h.Name, h.Year)).ToList())
            : ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(hits.Refusal!.Code, hits.Refusal.Message);
    }

    public Task<ApiResult<HostCallView>> GetHostCallAsync(string link, Guid night, Guid personId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, read: true, (n, me) => hostCall.GetForAsync(n, me, ct), ct);

    public Task<ApiResult<HostCallView>> NominateAsync(string link, Guid night, Guid personId, int bggId, bool preferred, int? minPlayers, int? maxPlayers, CancellationToken ct) =>
        AsHostAsync(link, night, personId, read: false, (n, me) => hostCall.NominateForAsync(n, bggId, preferred, minPlayers, maxPlayers, me, ct), ct);

    public Task<ApiResult<HostCallView>> WithdrawNominationAsync(string link, Guid night, Guid personId, Guid nominationId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, read: false, (n, me) => hostCall.WithdrawForAsync(n, nominationId, me, ct), ct);

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(string link, Guid night, Guid personId, Guid nominationId, CancellationToken ct) =>
        AsHostAsync(link, night, personId, read: false, (n, me) => hostCall.MarkPreferredForAsync(n, nominationId, me, ct), ct);

    public Task<ApiResult<HostCallView>> SetPlayersAsync(string link, Guid night, Guid personId, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct) =>
        AsHostAsync(link, night, personId, read: false, (n, me) => hostCall.SetPlayersForAsync(n, nominationId, minPlayers, maxPlayers, me, ct), ct);

    public Task<ApiResult<HostCallView>> AddExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, int? bggId, string name, CancellationToken ct) =>
        AsHostAsync(link, night, personId, read: false, (n, me) => hostCall.AddExpansionForAsync(n, nominationId, bggId, name, me, ct), ct);

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(string link, Guid night, Guid personId, Guid nominationId, string name, CancellationToken ct) =>
        AsHostAsync(link, night, personId, read: false, (n, me) => hostCall.RemoveExpansionForAsync(n, nominationId, name, me, ct), ct);

    private async Task<ApiResult<HostCallView>> AsHostAsync(
        string link, Guid night, Guid personId, bool read, Func<GameNightId, PersonId, Task<ApiResult<HostCallView>>> action, CancellationToken ct)
    {
        var (_, channel) = await ActorForAsync(personId);
        Result<GameNightId> target;
        if (read)
        {
            var seen = await ResolveNightAsync(link, night, ct);
            target = seen.IsSuccess ? Result<GameNightId>.Ok(seen.Value.Night) : seen.Refusal!;
        }
        else
        {
            target = await ResolveWritableAsync(link, night, channel, ct);
        }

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
            return ApiResult<HostCallView>.Fail("account-holder", $"{person.DisplayName} has an account, so they need to sign in to change their nominations.");
        }

        return await action(target.Value, person.Id);
    }

    /// <summary>A signed-in member changing their own entries acts as themselves; anyone else acts through the open link.</summary>
    private async Task<(PersonId? Actor, Channel Channel)> ActorForAsync(Guid personId)
    {
        var me = await current.GetPersonIdAsync();
        return me is { } m && m.Value == personId ? (m, Channel.SignedIn) : (me, Channel.OpenLink);
    }

    private async Task<Guid?> SignedInAccountAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await people.GetAsync(me, ct) is { Kind: PersonKindDto.Account } p ? p.Id.Value : null;

    /// <summary>An open link resolves to its night (refusing replaced or unknown links); the invite link to the current night.</summary>
    private async Task<Result<LinkAccess>> ResolveLinkAsync(string link, CancellationToken ct)
    {
        if (invitations.IsInvite(link))
        {
            return Result<LinkAccess>.Ok(new LinkAccess((await nights.GetCurrentAsync(ct))?.Id, false, true));
        }

        var target = await nights.ResolveOpenLinkAsync(link, ct);
        return target.IsSuccess
            ? Result<LinkAccess>.Ok(new LinkAccess(target.Value!.GameNightId, target.Value.Closed, false))
            : target.Refusal!;
    }

    /// <summary>The night asked for (any upcoming night) or, with none, the link's own night.</summary>
    private async Task<Result<(GameNightId Night, bool Closed)>> ResolveNightAsync(string link, Guid? night, CancellationToken ct)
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

            return Result<(GameNightId, bool)>.Ok((id, access.Value.Closed));
        }

        return access.Value!.DefaultNight is { } own
            ? Result<(GameNightId, bool)>.Ok((own, access.Value.Closed))
            : Refuse.NotFound("night-not-found", "There is no game night coming up.");
    }

    private async Task<Result<GameNightId>> ResolveWritableAsync(string link, Guid? night, Channel channel, CancellationToken ct)
    {
        var target = await ResolveNightAsync(link, night, ct);
        if (!target.IsSuccess)
        {
            return target.Refusal!;
        }

        return target.Value.Closed && channel == Channel.OpenLink
            ? Refuse.Forbidden("open-link-closed", "The organisers have closed this link. Please sign in to make changes.")
            : Result<GameNightId>.Ok(target.Value.Night);
    }

    internal static ApiResult<T> Fail<T>(Refusal r) => ApiResult<T>.Fail(r.Code, r.Message);

    internal static string FirstName(string displayName) => displayName.Split(' ', 2)[0];

    internal static PersonView ToView(PersonSummary p) => new(p.Id.Value, p.DisplayName, p.Kind == PersonKindDto.Account);

    internal static GameView ToView(GameDto g) =>
        new(g.Id.Value, g.BggId, g.Name, g.ImageUrl, g.MinPlayers, g.MaxPlayers, g.BestPlayers, g.PlayingTimeMinutes, g.Weight, g.BggRating);

    private static BallotView ToView(PersonId person, BallotDto? b) =>
        new(person.Value,
            b?.Ranks.Select(g => g.Value).ToList() ?? [],
            b?.Ok.Select(g => g.Value).ToList() ?? [],
            b?.No.Select(g => g.Value).ToList() ?? [],
            b?.UpdatedAt);
}
