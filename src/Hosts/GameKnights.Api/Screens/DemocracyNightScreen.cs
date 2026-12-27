using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Modes.Democracy;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Api.Screens;

/// <summary>
/// The whole of a Democracy night in one read (#113), composed from
/// GameNights (the night and who's coming), Selection (nominations, picks, phases), Seating (published tables, read
/// here so nothing upstream queries them) and Membership (how the club presents nights). Holds no rules and writes nothing:
/// ranking, marking OK, signing up and nominating use the existing operations.
/// </summary>
/// <remarks>
/// The caller is the signed-in person, else the name-only member the club-link cookie remembers. With neither, a
/// visitor holding the club link (<c>?link=</c>) sees the night with nothing marked theirs, as on the Night page.
/// No person id is ever taken from the request. A night that is not coming up, or not a Democracy night, is refused with
/// <c>night-not-found</c>, as the Night page refuses a past night.
/// </remarks>
public sealed class DemocracyNightScreen(
    IGameNightQueries nights,
    IPeopleQueries people,
    IMembershipQueries membership,
    ISelectionQueries selection,
    IGameQueries games,
    IRankOfferedGames rank,
    INominate nominate,
    IClubLink clubLink,
    NightViewer viewer,
    SeatingScreen seatingScreen)
{
    public const string SignInOrNameRequired = NightViewer.SignInOrNameRequired;

    /// <summary>This screen is Democracy's own: a night of any other mode is refused.</summary>
    private static readonly string Mode = new Democracy().Name;

    public async Task<ApiResult<DemocracyNight>> GetAsync(Guid night, string? link, CancellationToken ct)
    {
        var me = await viewer.CallerAsync(ct);
        if (me is null)
        {
            if (string.IsNullOrWhiteSpace(link))
            {
                return ApiResult<DemocracyNight>.Fail(SignInOrNameRequired, "Give your name through the club link, or sign in, to see the night.");
            }

            if (!await clubLink.IsCurrentAsync(link, ct))
            {
                return ApiResult<DemocracyNight>.Fail(Refuse.NotFound("link-invalid", "This link isn't valid any more. Ask an organiser for the club's latest link."));
            }
        }

        var nightId = new GameNightId(night);
        // The same nights as the Night page: a past night's names are never shown here.
        var coming = await OpenLinkScreen.ComingNightAsync(nights, nightId, ct);
        if (!coming.IsSuccess || await nights.GetAsync(nightId, ct) is not { } details)
        {
            return ApiResult<DemocracyNight>.Fail(coming.Refusal ?? Refuse.NotFound("night-not-found", "That game night isn't coming up."));
        }

        var nightSettings = await selection.GetNightSettingsAsync(nightId, ct);
        if (nightSettings.Mode != Mode)
        {
            return ApiResult<DemocracyNight>.Fail(Refuse.NotFound("night-not-found", "That game night isn't a Democracy night, so it has no Sheet view."));
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var phases = await selection.GetPhasesAsync(nightId, ct);
        var offered = await selection.GetOfferedGamesAsync(nightId, ct);
        var gameDetails = await games.GetManyAsync(offered.Select(o => o.GameId), ct);
        var registrations = await nights.GetRegistrationsAsync(nightId, ct);
        var names = await people.GetManyAsync(registrations.Select(r => r.PersonId).Concat(offered.SelectMany(o => o.Hosts.Select(h => h.Host))), ct);
        var ballots = (await selection.GetBallotsAsync(nightId, ct)).ToDictionary(b => b.PersonId);
        var maxRanks = nightSettings.MaxRanks;
        var shown = OpenLinkScreen.ShownNames(names);

        GameView? Game(GameId id) => gameDetails.TryGetValue(id, out var g) ? OpenLinkScreen.ToView(g) : null;

        // Hosts take the first rows, in the order they signed up; everyone else follows (#113).
        var hostIds = offered.SelectMany(o => o.Hosts.Select(h => h.Host)).ToHashSet();
        var signedUp = registrations.Where(r => names.ContainsKey(r.PersonId)).ToList();
        var ordered = signedUp.Where(r => hostIds.Contains(r.PersonId)).Concat(signedUp.Where(r => !hostIds.Contains(r.PersonId))).ToList();

        var participants = ordered.Select(r =>
        {
            var b = ballots.GetValueOrDefault(r.PersonId);
            // Each choice in the place it was given (a 3rd choice alone is the 3rd): an empty place is no game.
            var places = b?.Places ?? b?.Ranks ?? [];
            var ranks = Enumerable.Range(0, maxRanks).Select(i => i < places.Count ? Game(places[i]) : null).ToList();
            var ok = (b?.Ok ?? []).Select(Game).OfType<GameView>().ToList();
            return new DemocracyNightParticipant(r.PersonId.Value, shown(r.PersonId), r.PersonId == me, ranks, ok, hostIds.Contains(r.PersonId), b?.AnyGame ?? false,
                b?.PreferredComplexity?.ToString());
        }).ToList();

        var hostOrder = ordered.Select(r => r.PersonId).Where(hostIds.Contains)
            .Concat(hostIds.Where(h => ordered.All(r => r.PersonId != h)))
            .ToList();
        var hosts = hostOrder.Select(h => new DemocracyNightHost(
            h.Value, shown(h), h == me,
            offered.SelectMany(o => o.Hosts.Where(x => x.Host == h).Select(x => (Offer: o, Host: x)))
                .Where(x => gameDetails.ContainsKey(x.Offer.GameId))
                // By number, so marking one preferred or withdrawing one moves no other (FR-019).
                .OrderBy(x => x.Host.Number)
                // The game with this host's own tutorial, not the one last given for it: none when they gave none.
                .Select(x => new DemocracyNightNomination(x.Host.NominationId, Game(x.Offer.GameId)! with { TutorialLink = x.Host.TutorialLink }, x.Host.MinPlayers, x.Host.MaxPlayers, x.Host.Number))
                .ToList())).ToList();

        // The waiting list (#113), in join order.
        var waiting = await nights.GetWaitingListAsync(nightId, ct);
        var waitingNames = await people.GetManyAsync(waiting.Select(r => r.PersonId), ct);
        var waitingList = waiting.Where(r => waitingNames.ContainsKey(r.PersonId)).Select(r => OpenLinkScreen.ToView(waitingNames[r.PersonId])).ToList();

        var cancelled = details.Status == GameNightStatusDto.Cancelled;
        var tables = await seatingScreen.PublishedTablesAsync(nightId, ct);
        var votingOpen = !cancelled && tables is null && phases.Any(p => p.Purpose == PhasePurpose.Voting && p.State == PhaseStateDto.Open);
        var hostCallOpen = !cancelled && tables is null && phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State == PhaseStateDto.Open);
        var refusals = await RefusalsAsync(nightId, me, ct);

        return ApiResult<DemocracyNight>.Success(new DemocracyNight(
            new DemocracyNightFacts(nightId.Value, settings.Name, details.Name, details.Date, details.StartTime, details.ClosingTime, details.Venue,
                details.Capacity, details.Registered, cancelled),
            participants,
            waitingList,
            hosts,
            tables,
            await viewer.PresentationForAsync(me, settings, ct),
            settings.OfferNightPresentationChoice,
            // Not opened yet: its Host call has not started (FR-055d), as the Night page's NotOpenYet; nobody signs up.
            phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State != PhaseStateDto.Pending),
            votingOpen,
            hostCallOpen,
            refusals,
            me?.Value,
            maxRanks,
            nightSettings.MaxNominationsPerHost));
    }

    /// <summary>
    /// The codes Selection would refuse the caller's own changes with now, asked of Selection. A visitor nobody knows yet is
    /// asked for a name before either.
    /// </summary>
    private async Task<DemocracyNightRefusals> RefusalsAsync(GameNightId night, PersonId? caller, CancellationToken ct)
    {
        if (caller is not { } me)
        {
            return new DemocracyNightRefusals(SignInOrNameRequired, SignInOrNameRequired);
        }

        // A name-only member acts through the club link, with nobody signed in; an account acts signed in.
        var nameOnly = await people.GetAsync(me, ct) is { Kind: PersonKindDto.NameOnly };
        var (actor, channel) = nameOnly ? ((PersonId?)null, Channel.OpenLink) : (me, Channel.SignedIn);
        return new DemocracyNightRefusals(
            (await rank.MayCastAsync(night, me, actor, channel, ct))?.Code,
            (await nominate.MayNominateAsync(night, me, actor, channel, null, ct))?.Code);
    }
}
