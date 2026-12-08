using BoardGameClub.App.Auth;
using BoardGameClub.GameNights.Contracts;
using BoardGameClub.Games.Contracts;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.Selection.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.Web.Api;

namespace BoardGameClub.App.Screens;

/// <summary>
/// The host call: a signed-in member finds games (cache, then BGG) and nominates up to the club's
/// limit. Composes Games, Selection, GameNights and Membership; the rules live in the modules.
/// </summary>
public sealed class HostCallScreen(
    IGameNightQueries nights,
    IMembershipQueries membership,
    ISelectionQueries selection,
    IGameQueries games,
    IFindAGame find,
    INominate nominate,
    CurrentMember current)
{
    public async Task<ApiResult<HostCallView>> GetAsync(CancellationToken ct)
    {
        var night = await nights.GetCurrentAsync(ct);
        return night is null
            ? ApiResult<HostCallView>.Fail("night-not-found", "There is no game night coming up.")
            : await GetAsync(night.Id, ct);
    }

    public async Task<ApiResult<HostCallView>> GetAsync(GameNightId nightId, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignInFirst<HostCallView>();
        }

        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return ApiResult<HostCallView>.Fail("night-not-found", "That game night doesn't exist.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var role = await membership.GetRoleAsync(me, ct);
        if (role is null)
        {
            return ApiResult<HostCallView>.Fail("members-only", "You're signed in but not a club member yet. Open the invite link an organiser shared to join.");
        }

        var hostCall = (await selection.GetPhasesAsync(nightId, ct)).FirstOrDefault(p => p.Kind == PhaseKindDto.HostCall);
        var offered = await selection.GetOfferedGamesAsync(nightId, ct);
        var mine = offered.SelectMany(o => o.Hosts.Where(h => h.Host == me).Select(h => (o.GameId, h))).ToList();
        var details = await games.GetManyAsync(mine.Select(m => m.GameId), ct);

        return ApiResult<HostCallView>.Success(new HostCallView(
            nightId.Value,
            night.Date,
            hostCall is null ? null : new PhaseView(hostCall.Kind.ToString(), hostCall.OpensAt, hostCall.ClosesAt, hostCall.State.ToString()),
            settings.MaxNominationsPerHost,
            role == RoleDto.Organiser || hostCall?.State == PhaseStateDto.Open,
            mine.Where(m => details.ContainsKey(m.GameId))
                .Select(m => new MyNominationView(
                    m.h.NominationId,
                    OpenLinkScreen.ToView(details[m.GameId]),
                    m.h.Preferred,
                    m.h.MinPlayers,
                    m.h.MaxPlayers,
                    games.FitsTheNight(details[m.GameId], settings.TeachAllowanceMinutes, night.StartTime, night.ClosingTime),
                    m.h.Expansions.Select(e => e.Name).ToList(),
                    (details[m.GameId].Expansions ?? [])
                        .Where(x => m.h.Expansions.All(e => e.BggId != x.BggId))
                        .Select(x => new ExpansionChoiceView(x.BggId, ShortName(details[m.GameId].Name, x.Name)))
                        .OrderBy(x => x.Name)
                        .ToList(),
                    Math.Max(details[m.GameId].MaxPlayers, m.h.Expansions.Select(e => e.MaxPlayers ?? 0).DefaultIfEmpty(0).Max())))
                .OrderByDescending(m => m.Preferred).ThenBy(m => m.Game.Name)
                .ToList()));
    }

    public async Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchAsync(string query, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is null)
        {
            return SignInFirst<IReadOnlyList<GameSearchHitView>>();
        }

        var hits = await find.SearchAsync(query, ct);
        return hits.IsSuccess
            ? ApiResult<IReadOnlyList<GameSearchHitView>>.Success(hits.Value!.Select(h => new GameSearchHitView(h.BggId, h.Name, h.Year)).ToList())
            : OpenLinkScreen.Fail<IReadOnlyList<GameSearchHitView>>(hits.Refusal!);
    }

    public async Task<ApiResult<HostCallView>> NominateAsync(GameNightId night, int bggId, bool preferred, int? minPlayers, int? maxPlayers, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignInFirst<HostCallView>();
        }

        var game = await find.GetOrFetchAsync(bggId, ct);
        if (!game.IsSuccess)
        {
            return OpenLinkScreen.Fail<HostCallView>(game.Refusal!);
        }

        var r = await nominate.NominateAsync(new NominateRequest(night, game.Value!.Id, preferred, minPlayers, maxPlayers), me, ct);
        return r.IsSuccess ? await GetAsync(night, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    public async Task<ApiResult<HostCallView>> WithdrawAsync(GameNightId night, Guid nominationId, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignInFirst<HostCallView>();
        }

        var r = await nominate.WithdrawAsync(night, nominationId, me, ct);
        return r.IsSuccess ? await GetAsync(night, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    public async Task<ApiResult<HostCallView>> MarkPreferredAsync(GameNightId night, Guid nominationId, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignInFirst<HostCallView>();
        }

        var r = await nominate.MarkPreferredAsync(night, nominationId, me, ct);
        return r.IsSuccess ? await GetAsync(night, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    public async Task<ApiResult<HostCallView>> SetPlayersAsync(GameNightId night, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignInFirst<HostCallView>();
        }

        var r = await nominate.SetPlayersAsync(night, nominationId, minPlayers, maxPlayers, me, ct);
        return r.IsSuccess ? await GetAsync(night, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    /// <summary>A BGG expansion is looked up for its name and player maximum; free text is taken as typed.</summary>
    public async Task<ApiResult<HostCallView>> AddExpansionAsync(GameNightId night, Guid nominationId, int? bggId, string name, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignInFirst<HostCallView>();
        }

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

        var r = await nominate.AddExpansionAsync(night, nominationId, expansion, me, ct);
        return r.IsSuccess ? await GetAsync(night, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
    }

    public async Task<ApiResult<HostCallView>> RemoveExpansionAsync(GameNightId night, Guid nominationId, string name, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return SignInFirst<HostCallView>();
        }

        var r = await nominate.RemoveExpansionAsync(night, nominationId, name, me, ct);
        return r.IsSuccess ? await GetAsync(night, ct) : OpenLinkScreen.Fail<HostCallView>(r.Refusal!);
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

    private static ApiResult<T> SignInFirst<T>() => ApiResult<T>.Fail("members-only", "Sign in as a club member to nominate games.");
}
