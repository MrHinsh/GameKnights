using GameKnights.Selection.Modes.Democracy;
using System.Globalization;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Screens;

/// <summary>
/// Night control (FR-009, FR-010; design boards 14 and 15): the upcoming nights, skipped series dates
/// among them, and each phase of the chosen night with its counts. Phase changes go to Selection,
/// organiser-only and audited there. A night has two phases, host call then voting; voting is how people
/// sign up, so there is no registration phase of its own.
/// </summary>
public sealed class NightControlScreen(
    IGameNightQueries nights,
    ISelectionQueries selection,
    IControlPhases phases,
    ISeatingQueries seating,
    IMembershipQueries membership,
    CurrentMember current,
    TimeProvider clock)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    public async Task<ApiResult<NightControlView>> GetAsync(Guid? nightId, bool includeTablesPublished, CancellationToken ct)
    {
        if (await OrganiserAsync(ct) is null)
        {
            return ApiResult<NightControlView>.Fail("organisers-only", "Only organisers can control game nights.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var upcoming = await nights.GetUpcomingAsync(ct);
        var series = await nights.GetAllSeriesAsync(ct);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);

        var list = new List<NightListItemView>();
        var phasesOf = await selection.GetPhasesAsync(upcoming.Select(n => n.Id).ToList(), ct);
        foreach (var n in upcoming)
        {
            // Its open phase; else the last one that has closed ("Voting closed"); "Not open yet" only before any opened.
            var phases = phasesOf[n.Id];
            var open = phases.FirstOrDefault(p => p.State == PhaseStateDto.Open);
            var closed = phases.Where(p => p.State == PhaseStateDto.Closed).OrderBy(p => p.Kind).LastOrDefault();
            var status = open is not null ? $"{PhaseName(open.Kind)} open" : closed is not null ? $"{PhaseName(closed.Kind)} closed" : "Not open yet";
            list.Add(new NightListItemView(n.Id.Value, n.Date, n.SeriesId is null ? $"{n.Name ?? "Game night"} · One-off" : $"{n.Name} · {status}", status));
        }

        foreach (var s in series.Where(s => !s.Ended))
        {
            list.AddRange(s.SkippedDates.Where(d => d >= today).Select(d => new NightListItemView(null, d, $"{s.Name} · Skipped", "Skipped")));
        }

        list = list.OrderBy(i => i.Date).ToList();
        var chosen = nightId is { } id ? upcoming.FirstOrDefault(n => n.Id.Value == id) ?? await nights.GetAsync(new GameNightId(id), ct) : (upcoming.Count > 0 ? upcoming[0] : null);
        var detail = chosen is null ? null : await DetailAsync(chosen, zone, includeTablesPublished, ct);
        return ApiResult<NightControlView>.Success(new NightControlView(settings.Name, settings.TimeZone, list, detail));
    }

    /// <summary>Close, open, reopen or extend a phase.</summary>
    public async Task<ApiResult<NightControlView>> ChangeAsync(Guid nightId, string kind, string action, DateTimeOffset? until, bool includeTablesPublished, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<NightControlView>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        var night = new GameNightId(nightId);
        Refusal? refused;
        // The name must be in the night's mode's phase list, in any case (FR-003, #114).
        if (ModePhase.Find(await selection.GetPhaseListAsync(night, ct), kind) is { } phase)
        {
            // Phases lock when tables are published (FR-010); a night published before the lock existed is refused here too.
            if (action == "reopen" && (await seating.GetNightsWithPublishedTablesAsync([night], ct)).Contains(night))
            {
                return ApiResult<NightControlView>.Fail("tables-published", "Tables are published, so phases can't change. Change seats instead.");
            }

            var r = action switch
            {
                "close" => await phases.CloseAsync(night, phase, me, ct),
                "open" => await phases.OpenAsync(night, phase, me, ct),
                "reopen" => await phases.ReopenAsync(night, phase, until, me, ct),
                _ => await phases.ExtendAsync(night, phase, until, me, ct),
            };
            refused = r.Refusal;
        }
        else
        {
            return ApiResult<NightControlView>.Fail("phase-not-found", $"There's no phase called \"{kind}\".");
        }

        return refused is null ? await GetAsync(nightId, includeTablesPublished, ct) : ApiResult<NightControlView>.Fail(refused);
    }

    private async Task<NightDetailView> DetailAsync(GameNightDto night, TimeZoneInfo zone, bool includeTablesPublished, CancellationToken ct)
    {
        string Local(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, zone).ToString("dddd d MMM, HH:mm", En);

        var selectionPhases = await selection.GetPhasesAsync(night.Id, ct);
        var offered = await selection.GetOfferedGamesAsync(night.Id, ct);
        // Only people coming count as having picked; a host's default picks count as theirs (FR-016a).
        var picked = await selection.GetPeopleWhoHaveChosenAsync(night.Id, ct);
        // Who has picked is worked out from these same registrations, so they are read once.
        var registered = (await nights.GetRegistrationsAsync(night.Id, ct)).Count;
        bool? published = includeTablesPublished ? (await seating.GetNightsWithPublishedTablesAsync([night.Id], ct)).Contains(night.Id) : null;
        var hosts = offered.SelectMany(o => o.Hosts.Select(h => h.Host)).Distinct().Count();

        string When(PhaseStateDto state, DateTimeOffset? opens, DateTimeOffset? closes) => state switch
        {
            PhaseStateDto.Open => closes is { } c ? $"Closes {Local(c)}" : "Open until you close it",
            PhaseStateDto.Pending => opens is { } o ? $"Opens {Local(o)}" : "Opens when the phase before it closes",
            _ => closes is { } c2 ? $"Closed {Local(c2)}" : "Closed",
        };

        var list = selectionPhases.Select(p => new PhaseControlView(
            p.Kind, PhaseName(p.Kind), p.State.ToString(), p.OpensAt, p.ClosesAt, When(p.State, p.OpensAt, p.ClosesAt),
            p.Kind == Democracy.HostCall
                ? $"{hosts} {(hosts == 1 ? "host" : "hosts")} offered {offered.Count} {(offered.Count == 1 ? "game" : "games")}"
                : SavedBallots.PickedSummary(picked.Count, registered),
            p.Locked)).ToList();

        return new NightDetailView(night.Id.Value, night.Name, night.Date, night.StartTime, night.ClosingTime, night.Venue, night.Capacity,
            registered, night.SeriesId is null, picked.Count, list, published);
    }

    private static string PhaseName(string kind) => kind == Democracy.HostCall ? "Host call" : Democracy.Voting;

    private async Task<PersonId?> OrganiserAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await membership.GetRoleAsync(me, ct) == RoleDto.Organiser ? me : null;
}
