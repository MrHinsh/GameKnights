using GameKnights.Selection.Modes.Democracy;
using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Api.Screens;

/// <summary>
/// The host call: a member, signed in or name-only through the club's link, finds games (the club's own, then
/// BGG) and nominates up to the club's limit. The open link calls the *For* methods with the person acting. Composes Games, Selection, GameNights and Membership; the rules live in the modules.
/// </summary>
public sealed class HostCallScreen(
    IGameNightQueries nights,
    IMembershipQueries membership,
    ISelectionQueries selection,
    IGameQueries games,
    IFindAGame find,
    INominate nominate,
    INightPlaces places,
    GameKnights.People.Contracts.IPeopleQueries people,
    CurrentMember current,
    GameKnights.Seating.Contracts.IManagePlacementRules policies,
    GameKnights.Seating.Contracts.ISeatingQueries seating)
{
    public async Task<ApiResult<HostCallView>> GetAsync(CancellationToken ct)
    {
        var night = await nights.GetCurrentAsync(ct);
        return night is null
            ? ApiResult<HostCallView>.Fail("night-not-found", "There is no game night coming up.")
            : await GetAsync(night.Id, ct);
    }

    public Task<ApiResult<HostCallView>> GetAsync(GameNightId nightId, CancellationToken ct) =>
        AsMeAsync(me => GetForAsync(nightId, me, ct));

    public async Task<ApiResult<HostCallView>> GetForAsync(GameNightId nightId, PersonId me, CancellationToken ct)
    {
        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return ApiResult<HostCallView>.Fail("night-not-found", "That game night doesn't exist.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var tableTeachByDefault = await policies.TableTeachByDefaultAsync(nightId, ct);
        var role = await membership.GetRoleAsync(me, ct);
        // A name-only member hosts without an account (decided 2026-12-09); an account must have joined.
        if (role is null && await people.GetAsync(me, ct) is not { Kind: GameKnights.People.Contracts.PersonKindDto.NameOnly })
        {
            return ApiResult<HostCallView>.Fail("members-only", "You're signed in but not a club member yet. Sign out, open the club link an organiser shared, then press Sign in there to join.");
        }

        var hostCall = (await selection.GetPhasesAsync(nightId, ct)).FirstOrDefault(p => p.Kind == Democracy.HostCall);
        var offered = await selection.GetOfferedGamesAsync(nightId, ct);
        var mine = offered.SelectMany(o => o.Hosts.Where(h => h.Host == me).Select(h => (o.GameId, h))).ToList();
        var details = await games.GetManyAsync(mine.Select(m => m.GameId), ct);
        // The count of voters who need a teach for each of the host's games, never who (FR-016d, T170).
        IReadOnlyList<BallotDto> ballots = mine.Count == 0 ? [] : await selection.GetBallotsAsync(nightId, ct);
        int NeedsTeach(GameId game) => ballots.Count(b => b.Teach is { } t && t.TryGetValue(game, out var a) && a == TeachAnswer.NeedsTeach);
        // Each of the host's own games' points so far (FR-016c): FR-022's points, from the ballots with the night's points per rank.
        var snapshot = await selection.GetNightSettingsAsync(nightId, ct);
        var points = await seating.GetNightPointsAsync(nightId, ct) ?? await seating.GetNightOpeningPointsAsync(nightId, ct);
        var voterBallots = ballots.Select(b => new GameKnights.Seating.Contracts.VoterBallot(b.PersonId, b.Places ?? b.Ranks, b.Ok)).ToList();

        return ApiResult<HostCallView>.Success(new HostCallView(
            nightId.Value,
            night.Date,
            hostCall is null ? null : new PhaseView(hostCall.Kind, hostCall.OpensAt, hostCall.ClosesAt, hostCall.State.ToString()),
            snapshot.MaxNominationsPerHost,
            // Someone who isn't coming to a full night, or while anyone waits, can't offer a game (#113, FR-008).
            night.Status != GameNightStatusDto.Cancelled && (role == RoleDto.Organiser || (hostCall?.State == PhaseStateDto.Open && await places.NoPlaceForAsync(nightId, me, ct) is null)),
            mine.Where(m => details.ContainsKey(m.GameId))
                .Select(m => new MyNominationView(
                    m.h.NominationId,
                    OpenLinkScreen.ToView(details[m.GameId]),
                    m.h.Preferred,
                    m.h.MinPlayers,
                    m.h.MaxPlayers,
                    games.FitsTheNight(details[m.GameId], settings.TeachAllowanceMinutes ?? 0, willingToTeach: m.h.Teaching == TeachingChoice.WillingToTeach, night.StartTime, night.ClosingTime),
                    m.h.Expansions.Select(e => e.Name).ToList(),
                    (details[m.GameId].Expansions ?? [])
                        .Where(x => m.h.Expansions.All(e => e.BggId != x.BggId))
                        .Select(x => new ExpansionChoiceView(x.BggId, ShortName(details[m.GameId].Name, x.Name)))
                        .OrderBy(x => x.Name)
                        .ToList(),
                    Math.Max(details[m.GameId].MaxPlayers, m.h.Expansions.Select(e => e.MaxPlayers ?? 0).DefaultIfEmpty(0).Max()),
                    m.h.Teaching.ToString(),
                    m.h.TutorialLink,
                    NeedsTeach(m.GameId),
                    m.h.TableTeach,
                    tableTeachByDefault,
                    points.For(m.GameId, voterBallots),
                    m.h.Number))
                // By number: marking one preferred or withdrawing one moves no other (FR-019).
                .OrderBy(m => m.Number)
                .ToList()));
    }

    public Task<ApiResult<HostCallView>> NominateAsync(GameNightId night, GameChoiceInput choice, bool preferred, int? minPlayers, int? maxPlayers, int? number, CancellationToken ct) =>
        AsMeAsync(me => NominateForAsync(night, choice, preferred, minPlayers, maxPlayers, number, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> NominateForAsync(GameNightId night, GameChoiceInput choice, bool preferred, int? minPlayers, int? maxPlayers, int? number, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        // Asked first: choosing a game can add it to the club's games, and a refused offer saves nothing (FR-008, FR-019).
        // Only an expansion or accessory chosen by its BGG id is saved, with its mark, and refused after that.
        if (await nominate.MayNominateAsync(night, me, actor, channel, number, ct, PlayersOfNew(choice), minPlayers, maxPlayers) is { } refused)
        {
            return OpenLinkScreen.Fail<HostCallView>(refused);
        }

        var game = await ChooseAsync(choice, me, ct);
        if (!game.IsSuccess)
        {
            return OpenLinkScreen.Fail<HostCallView>(game.Refusal!);
        }

        var r = await nominate.NominateAsync(new NominateRequest(night, game.Value!.Id, preferred, minPlayers, maxPlayers, number), me, actor, channel, ct);
        if (r.IsSuccess && game.Value.TutorialLink is { } tutorial)
        {
            // The game's stored tutorial link is prefilled on the new nomination (spec cab7997).
            await nominate.SetTutorialLinkAsync(night, r.Value!.NominationId, tutorial, actor, channel, ct);
        }

        return await AnsweredAsync(night, me, r, ct);
    }

    /// <summary>The players of a game typed in as not on BGG, which is saved only to be offered; null for any other.</summary>
    private static PlayerRange? PlayersOfNew(GameChoiceInput choice) =>
        choice.NotOnBgg is { } own ? new PlayerRange(own.MinPlayers, own.MaxPlayers) : null;

    /// <summary>The host call after a nomination, with the nomination it replaced, if any (FR-019).</summary>
    private async Task<ApiResult<HostCallView>> AnsweredAsync(GameNightId night, PersonId host, Result<OfferedHostDto> nominated, CancellationToken ct)
    {
        if (!nominated.IsSuccess)
        {
            return OpenLinkScreen.Fail<HostCallView>(nominated.Refusal!);
        }

        var view = await GetForAsync(night, host, ct);
        return view.Value is { } v ? ApiResult<HostCallView>.Success(v with { ReplacedNominationId = nominated.Value!.ReplacedNominationId }) : view;
    }

    /// <summary>
    /// The game a nomination is for: a BGG game (loaded from BGG and saved if needed), a game already in the
    /// club's games, or a new game not on BGG, saved in the club's games with the host as who added it (FR-012d).
    /// </summary>
    private async Task<Result<GameDto>> ChooseAsync(GameChoiceInput choice, PersonId me, CancellationToken ct)
    {
        if (choice.NotOnBgg is { } own)
        {
            return await find.AddNotOnBggAsync(own, me, ct);
        }

        if (choice.GameId is { } id)
        {
            return await games.GetAsync(new GameId(id), ct) is { } saved
                ? Result<GameDto>.Ok(saved)
                : Refuse.NotFound("game-not-found", "That game isn't in the club's games.");
        }

        return choice.BggId is { } bggId
            ? await find.GetOrFetchAsync(bggId, ct)
            : Refuse.Invalid("game-missing", "Choose a game: a BGG game, a club game, or one that isn't on BGG.");
    }

    /// <summary>The host who added a game not on BGG changes its details (FR-012d); the night's host call comes back.</summary>
    public Task<ApiResult<HostCallView>> EditGameAsync(GameNightId night, Guid gameId, OwnGameInput input, CancellationToken ct) =>
        AsMeAsync(me => EditGameForAsync(night, gameId, input, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> EditGameForAsync(GameNightId night, Guid gameId, OwnGameInput input, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var r = await find.EditNotOnBggAsync(new GameId(gameId), input, me, ct);
        if (r.IsSuccess)
        {
            // The host's own nomination of it takes the new player range (FR-037).
            foreach (var o in (await selection.GetOfferedGamesAsync(night, ct)).Where(o => o.GameId.Value == gameId))
            {
                foreach (var h in o.Hosts.Where(h => h.Host == me))
                {
                    await nominate.SetPlayersAsync(night, h.NominationId, input.MinPlayers, input.MaxPlayers, actor, channel, ct);
                }
            }
        }

        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    /// <summary>An organiser nominates a game for a chosen member (proxy, audited), at any time (M21).</summary>
    public Task<ApiResult<HostCallView>> NominateForMemberAsync(GameNightId night, PersonId member, GameChoiceInput choice, bool preferred, int? minPlayers, int? maxPlayers, int? number, CancellationToken ct) =>
        AsMeAsync(async organiser =>
        {
            if (await nominate.MayNominateForAsync(night, member, organiser, number, ct, PlayersOfNew(choice), minPlayers, maxPlayers) is { } refused)
            {
                return OpenLinkScreen.Fail<HostCallView>(refused);
            }

            var game = await ChooseAsync(choice, member, ct);
            if (!game.IsSuccess)
            {
                return OpenLinkScreen.Fail<HostCallView>(game.Refusal!);
            }

            var r = await nominate.NominateForAsync(new NominateRequest(night, game.Value!.Id, preferred, minPlayers, maxPlayers, number), member, organiser, Channel.SignedIn, ct);
            return await AnsweredAsync(night, member, r, ct);
        });

    /// <summary>An organiser withdraws a member's nomination for them (M21).</summary>
    public Task<ApiResult<HostCallView>> WithdrawForMemberAsync(GameNightId night, PersonId member, Guid nominationId, CancellationToken ct) =>
        AsMeAsync(async organiser =>
        {
            var r = await nominate.WithdrawAsync(night, nominationId, organiser, Channel.SignedIn, ct);
            return r.IsSuccess ? await GetForAsync(night, member, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
        });

    public Task<ApiResult<HostCallView>> WithdrawAsync(GameNightId night, Guid nominationId, CancellationToken ct) =>
        AsMeAsync(me => WithdrawForAsync(night, nominationId, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> WithdrawForAsync(GameNightId night, Guid nominationId, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var r = await nominate.WithdrawAsync(night, nominationId, actor, channel, ct);
        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(GameNightId night, Guid nominationId, CancellationToken ct) =>
        AsMeAsync(me => MarkPreferredForAsync(night, nominationId, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> MarkPreferredForAsync(GameNightId night, Guid nominationId, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var r = await nominate.MarkPreferredAsync(night, nominationId, me, actor, channel, ct);
        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    public Task<ApiResult<HostCallView>> SetPlayersAsync(GameNightId night, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct) =>
        AsMeAsync(me => SetPlayersForAsync(night, nominationId, minPlayers, maxPlayers, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> SetPlayersForAsync(GameNightId night, Guid nominationId, int minPlayers, int maxPlayers, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var r = await nominate.SetPlayersAsync(night, nominationId, minPlayers, maxPlayers, actor, channel, ct);
        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    /// <summary>How the game is learned (FR-012b): WatchVideo, WillingToTeach or MustWatchVideo.</summary>
    public Task<ApiResult<HostCallView>> SetTeachingAsync(GameNightId night, Guid nominationId, string teaching, CancellationToken ct) =>
        AsMeAsync(me => SetTeachingForAsync(night, nominationId, teaching, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> SetTeachingForAsync(GameNightId night, Guid nominationId, string teaching, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        if (!Enum.TryParse<TeachingChoice>(teaching, ignoreCase: true, out var choice) || !Enum.IsDefined(choice))
        {
            return ApiResult<HostCallView>.Fail("teaching-unknown", "Choose WatchVideo, WillingToTeach or MustWatchVideo.");
        }

        var r = await nominate.SetTeachingAsync(night, nominationId, choice, actor, channel, ct);
        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    /// <summary>The host's table-teach switch for their own table (FR-046a, T221); null goes back to the club's policy.</summary>
    public Task<ApiResult<HostCallView>> SetTableTeachAsync(GameNightId night, Guid nominationId, bool? on, CancellationToken ct) =>
        AsMeAsync(me => SetTableTeachForAsync(night, nominationId, on, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> SetTableTeachForAsync(GameNightId night, Guid nominationId, bool? on, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var r = await nominate.SetTableTeachAsync(night, nominationId, on, actor, channel, ct);
        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    /// <summary>The host's tutorial link for the game (FR-012a); empty clears it.</summary>
    public Task<ApiResult<HostCallView>> SetTutorialLinkAsync(GameNightId night, Guid nominationId, string? tutorialLink, CancellationToken ct) =>
        AsMeAsync(me => SetTutorialLinkForAsync(night, nominationId, tutorialLink, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> SetTutorialLinkForAsync(GameNightId night, Guid nominationId, string? tutorialLink, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var r = await nominate.SetTutorialLinkAsync(night, nominationId, tutorialLink, actor, channel, ct);
        if (r.IsSuccess
            && (await selection.GetOfferedGamesAsync(night, ct)).FirstOrDefault(o => o.Hosts.Any(h => h.NominationId == nominationId)) is { } offered)
        {
            // The latest change becomes the game's tutorial link, prefilled on later nominations of it (spec cab7997).
            await find.SetTutorialLinkAsync(offered.GameId, tutorialLink, ct);
        }

        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    /// <summary>A BGG expansion is looked up for its name and player maximum; free text is taken as typed.</summary>
    public Task<ApiResult<HostCallView>> AddExpansionAsync(GameNightId night, Guid nominationId, int? bggId, string name, CancellationToken ct) =>
        AsMeAsync(me => AddExpansionForAsync(night, nominationId, bggId, name, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> AddExpansionForAsync(GameNightId night, Guid nominationId, int? bggId, string name, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var expansion = new ExpansionDto(null, name ?? "", null);
        if (bggId is { } id)
        {
            var found = await find.GetExpansionAsync(id, ct);
            if (!found.IsSuccess)
            {
                return OpenLinkScreen.Fail<HostCallView>(found.Refusal!);
            }

            var gameId = (await selection.GetOfferedGamesAsync(night, ct))
                .FirstOrDefault(o => o.Hosts.Any(h => h.NominationId == nominationId))?.GameId;
            var game = gameId is { } g ? await games.GetAsync(g, ct) : null;
            expansion = new ExpansionDto(id, ShortName(game?.Name ?? "", found.Value!.Name), found.Value.MaxPlayers);
        }

        var r = await nominate.AddExpansionAsync(night, nominationId, expansion, actor, channel, ct);
        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(GameNightId night, Guid nominationId, string name, CancellationToken ct) =>
        AsMeAsync(me => RemoveExpansionForAsync(night, nominationId, name, me, me, Channel.SignedIn, ct));

    public async Task<ApiResult<HostCallView>> RemoveExpansionForAsync(GameNightId night, Guid nominationId, string name, PersonId me, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var r = await nominate.RemoveExpansionAsync(night, nominationId, name, actor, channel, ct);
        return r.IsSuccess ? await GetForAsync(night, me, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    /// <summary>"Lords of Waterdeep: Scoundrels of Skullport" on Lords of Waterdeep is shown as "Scoundrels of Skullport".</summary>
    public static string ShortName(string game, string expansion)
    {
        foreach (var separator in new[] { ": ", " – ", " - " })
        {
            var prefix = game + separator;
            if (game.Length > 0 && expansion.Length > prefix.Length && expansion.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return expansion[prefix.Length..];
            }
        }

        return expansion;
    }

    private async Task<ApiResult<HostCallView>> AsMeAsync(Func<PersonId, Task<ApiResult<HostCallView>>> action) =>
        await current.GetPersonIdAsync() is { } me ? await action(me) : SignInFirst<HostCallView>();

    private static ApiResult<T> SignInFirst<T>() => ApiResult<T>.Fail("members-only", "Sign in, or use the link your organisers shared, to nominate games.");
}
