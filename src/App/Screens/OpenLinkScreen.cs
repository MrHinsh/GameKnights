using BoardGameClub.GameNights.Contracts;
using BoardGameClub.Games.Contracts;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.People.Contracts;
using BoardGameClub.Selection.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;
using BoardGameClub.Web.Api;

namespace BoardGameClub.App.Screens;

/// <summary>
/// The open link: anyone with it can register a name, rank games, withdraw, and change entries of
/// name-only members, with no account. Composes People, GameNights, Selection and Games; holds no rules.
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
    CurrentMember current)
{
    public async Task<ApiResult<OpenLinkView>> GetAsync(string link, CancellationToken ct)
    {
        var target = await nights.ResolveOpenLinkAsync(link, ct);
        if (!target.IsSuccess)
        {
            return Fail<OpenLinkView>(target.Refusal!);
        }

        var nightId = target.Value!.GameNightId;
        var night = (await nights.GetAsync(nightId, ct))!;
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
                    games.FitsTheNight(g, settings.TeachAllowanceMinutes, night.StartTime, night.ClosingTime),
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
            night.Date,
            night.StartTime,
            night.ClosingTime,
            night.Venue,
            night.Capacity,
            night.Registered,
            target.Value.Closed,
            phases.Select(p => new PhaseView(p.Kind.ToString(), p.OpensAt, p.ClosesAt, p.State.ToString())).ToList(),
            offeredViews,
            nameOnly.Select(ToView).ToList(),
            registrations.Where(r => names.ContainsKey(r.PersonId)).Select(r => ToView(names[r.PersonId])).ToList(),
            settings.MaxRanks,
            participants,
            await SignedInAccountAsync(ct)));
    }

    public async Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, string name, CancellationToken ct)
    {
        var nightId = await ResolveWritableAsync(link, ct);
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

    public async Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid personId, CancellationToken ct)
    {
        var nightId = await ResolveWritableAsync(link, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<PersonView>(nightId.Refusal!);
        }

        var person = await people.GetAsync(new PersonId(personId), ct);
        if (person is null)
        {
            return ApiResult<PersonView>.Fail("person-not-found", "We don't know that name.");
        }

        var registered = await register.RegisterAsync(nightId.Value, person.Id, await current.GetPersonIdAsync(), Channel.OpenLink, ct);
        return registered.IsSuccess ? ApiResult<PersonView>.Success(ToView(person)) : Fail<PersonView>(registered.Refusal!);
    }

    public async Task<ApiResult<bool>> WithdrawAsync(string link, Guid personId, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveWritableAsync(link, channel, ct);
        if (!nightId.IsSuccess)
        {
            return Fail<bool>(nightId.Refusal!);
        }

        var result = await register.WithdrawAsync(nightId.Value, new PersonId(personId), actor, channel, ct);
        return result.IsSuccess ? ApiResult<bool>.Success(true) : Fail<bool>(result.Refusal!);
    }

    public async Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid personId, CancellationToken ct)
    {
        var target = await nights.ResolveOpenLinkAsync(link, ct);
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

        var ballot = await selection.GetBallotAsync(target.Value!.GameNightId, person.Id, ct);
        return ApiResult<BallotView>.Success(ToView(person.Id, ballot));
    }

    public async Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid personId, BallotInput input, CancellationToken ct)
    {
        var (actor, channel) = await ActorForAsync(personId);
        var nightId = await ResolveWritableAsync(link, channel, ct);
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

    /// <summary>A signed-in member changing their own entries acts as themselves; anyone else acts through the open link.</summary>
    private async Task<(PersonId? Actor, Channel Channel)> ActorForAsync(Guid personId)
    {
        var me = await current.GetPersonIdAsync();
        return me is { } m && m.Value == personId ? (m, Channel.SignedIn) : (me, Channel.OpenLink);
    }

    private async Task<Guid?> SignedInAccountAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await people.GetAsync(me, ct) is { Kind: PersonKindDto.Account } p ? p.Id.Value : null;

    private Task<Result<GameNightId>> ResolveWritableAsync(string link, CancellationToken ct) => ResolveWritableAsync(link, Channel.OpenLink, ct);

    private async Task<Result<GameNightId>> ResolveWritableAsync(string link, Channel channel, CancellationToken ct)
    {
        var target = await nights.ResolveOpenLinkAsync(link, ct);
        if (!target.IsSuccess)
        {
            return target.Refusal!;
        }

        return target.Value!.Closed && channel == Channel.OpenLink
            ? Refuse.Forbidden("open-link-closed", "The organisers have closed this link. Please sign in to make changes.")
            : Result<GameNightId>.Ok(target.Value.GameNightId);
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
