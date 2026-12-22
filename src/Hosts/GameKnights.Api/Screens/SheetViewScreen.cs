using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Sheet view (#113, research R2): a Democracy night laid out like the club's sign-up sheet, composed in one call from
/// GameNights (the night and who's coming), Selection (nominations, picks, phases), Seating (published tables, read
/// here so nothing upstream queries them) and Membership (the club's view settings). Holds no rules and writes nothing:
/// picking, ticking, signing up and nominating use the existing operations.
/// </summary>
/// <remarks>
/// The caller is the signed-in person, else the name-only member the club-link cookie remembers. With neither, a
/// visitor holding the club link (<c>?link=</c>) sees the sheet with no card theirs, as on the Night page.
/// No person id is ever taken from the request. A night that is not coming up, or not a Democracy night, is refused with
/// <c>night-not-found</c>, as the Night page refuses a past night.
/// </remarks>
public sealed class SheetViewScreen(
    IGameNightQueries nights,
    IPeopleQueries people,
    IMembershipQueries membership,
    ISelectionQueries selection,
    IGameQueries games,
    IClubLink clubLink,
    NightViewer viewer,
    SeatingScreen seatingScreen)
{
    public const string SignInOrNameRequired = NightViewer.SignInOrNameRequired;

    /// <summary>The Useful links column: the board's four text blocks. Text only; nothing on the sheet leads off it.</summary>
    public static readonly IReadOnlyList<SheetLinkView> UsefulLinks =
    [
        new("Nominated Games Info", "This week's nominated games, from Board Game Geek: complexity, play time and rating: on each game in the popups."),
        new("YouTube Tutorials", "Tutorials to help you learn this week's tabled games: each game's tutorial is on its card in the popups."),
        new("I'd Like to Play", "Add games you'd like to play in future."),
        new("Club link - Copy Here", "Share the club link with friends and family: it is the address of this page."),
    ];

    public async Task<ApiResult<SheetView>> GetAsync(Guid night, string? link, CancellationToken ct)
    {
        var me = await viewer.CallerAsync(ct);
        if (me is null)
        {
            if (string.IsNullOrWhiteSpace(link))
            {
                return ApiResult<SheetView>.Fail(SignInOrNameRequired, "Give your name through the club link, or sign in, to see the sheet.");
            }

            if (!await clubLink.IsCurrentAsync(link, ct))
            {
                return ApiResult<SheetView>.Fail(Refuse.NotFound("link-invalid", "This link isn't valid any more. Ask an organiser for the club's latest link."));
            }
        }

        var nightId = new GameNightId(night);
        // The same nights as the Night page: a past night's names are never shown here.
        var coming = await OpenLinkScreen.ComingNightAsync(nights, nightId, ct);
        if (!coming.IsSuccess || await nights.GetAsync(nightId, ct) is not { } details)
        {
            return ApiResult<SheetView>.Fail(coming.Refusal ?? Refuse.NotFound("night-not-found", "That game night isn't coming up."));
        }

        var nightSettings = await selection.GetNightSettingsAsync(nightId, ct);
        if (!NightViewChoice.IsDemocracy(nightSettings.Mode))
        {
            return ApiResult<SheetView>.Fail(Refuse.NotFound("night-not-found", "That game night isn't a Democracy night, so it has no Sheet view."));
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

        // Hosts take the first rows, in the order they signed up; everyone else follows (board: Host NN = Participant NN).
        var hostIds = offered.SelectMany(o => o.Hosts.Select(h => h.Host)).ToHashSet();
        var signedUp = registrations.Where(r => names.ContainsKey(r.PersonId)).ToList();
        var ordered = signedUp.Where(r => hostIds.Contains(r.PersonId)).Concat(signedUp.Where(r => !hostIds.Contains(r.PersonId))).ToList();

        var participants = ordered.Select(r =>
        {
            var b = ballots.GetValueOrDefault(r.PersonId);
            // Each choice in the cell it was made in (a 3rd choice alone is the 3rd): an empty place is no game.
            var ranks = b?.Places ?? b?.Ranks ?? [];
            var picks = Enumerable.Range(0, maxRanks).Select(i => i < ranks.Count ? Game(ranks[i]) : null).ToList();
            var ok = (b?.Ok ?? []).Select(Game).OfType<GameView>().ToList();
            return new SheetParticipantView(r.PersonId.Value, shown(r.PersonId), r.PersonId == me, picks, ok, hostIds.Contains(r.PersonId));
        }).ToList();

        var hostOrder = ordered.Select(r => r.PersonId).Where(hostIds.Contains)
            .Concat(hostIds.Where(h => ordered.All(r => r.PersonId != h)))
            .ToList();
        var hosts = hostOrder.Select(h => new SheetHostView(
            h.Value, shown(h), h == me,
            offered.SelectMany(o => o.Hosts.Where(x => x.Host == h).Select(x => (Offer: o, Host: x)))
                .Where(x => gameDetails.ContainsKey(x.Offer.GameId))
                .OrderByDescending(x => x.Host.Preferred)
                .Select(x => new SheetNominationView(x.Host.NominationId, Game(x.Offer.GameId)!, x.Host.MinPlayers, x.Host.MaxPlayers))
                .ToList())).ToList();

        // The Reserves List (#113), in join order.
        var reserveList = await nights.GetReservesAsync(nightId, ct);
        var reserveNames = await people.GetManyAsync(reserveList.Select(r => r.PersonId), ct);
        var reserves = reserveList.Where(r => reserveNames.ContainsKey(r.PersonId)).Select(r => OpenLinkScreen.ToView(reserveNames[r.PersonId])).ToList();

        var cancelled = details.Status == GameNightStatusDto.Cancelled;
        var tables = await seatingScreen.PublishedTablesAsync(nightId, ct);
        var votingOpen = !cancelled && tables is null && phases.Any(p => p.Kind == "Voting" && p.State == PhaseStateDto.Open);
        var hostCallOpen = !cancelled && tables is null && phases.Any(p => p.Kind == "HostCall" && p.State == PhaseStateDto.Open);
        var reason = cancelled ? "This night is cancelled."
            : tables is not null ? "The tables are published, so picks are closed."
            : !votingOpen ? "Picking is closed until an organiser opens it."
            : null;

        return ApiResult<SheetView>.Success(new SheetView(
            new SheetNightView(nightId.Value, settings.Name, details.Name, details.Date, details.StartTime, details.ClosingTime, details.Venue,
                details.Capacity, details.Registered, cancelled),
            participants,
            reserves,
            hosts,
            tables,
            UsefulLinks,
            new SheetViewSettings(await viewer.EffectiveViewAsync(me, settings, ct), settings.ShowViewSwitch),
            // Not open yet: its Host call has not started (FR-055d), as the Night page's NotOpenYet; nobody signs up.
            new SheetPhaseView(votingOpen, hostCallOpen, reason, NotOpenYet: !phases.Any(p => p.Kind == "HostCall" && p.State != PhaseStateDto.Pending)),
            me?.Value,
            maxRanks));
    }
}
