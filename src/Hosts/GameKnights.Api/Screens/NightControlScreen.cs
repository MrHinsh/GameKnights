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
    IScheduleNights schedule,
    ISelectionQueries selection,
    IControlPhases phases,
    ISeatingQueries seating,
    IMembershipQueries membership,
    CurrentMember current,
    TimeProvider clock)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    public async Task<ApiResult<NightControlView>> GetAsync(Guid? nightId, CancellationToken ct)
    {
        if (await OrganiserAsync(ct) is not { } me)
        {
            return ApiResult<NightControlView>.Fail("organisers-only", "Only organisers can control game nights.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var upcoming = await nights.GetUpcomingAsync(ct);
        var series = (await schedule.ListSeriesAsync(me, ct)).Value ?? [];
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);

        var list = new List<NightListItemView>();
        foreach (var n in upcoming)
        {
            // Its open phase; else the last one that has closed ("Voting closed"); "Not open yet" only before any opened.
            var phases = await selection.GetPhasesAsync(n.Id, ct);
            var open = phases.FirstOrDefault(p => p.State == PhaseStateDto.Open);
            var closed = phases.Where(p => p.State == PhaseStateDto.Closed).OrderBy(p => p.Kind).LastOrDefault();
            var nominating = ModePhase.WithRole(await selection.GetPhaseListAsync(n.Id, ct), PhaseRole.Nominating);
            var status = open is not null ? $"{PhaseName(open.Kind, nominating)} open" : closed is not null ? $"{PhaseName(closed.Kind, nominating)} closed" : "Not open yet";
            list.Add(new NightListItemView(n.Id.Value, n.Date, n.SeriesId is null ? $"{n.Name ?? "Game night"} · One-off" : $"{n.Name} · {status}", status));
        }

        foreach (var s in series.Where(s => !s.Ended))
        {
            list.AddRange(s.SkippedDates.Where(d => d >= today).Select(d => new NightListItemView(null, d, $"{s.Name} · Skipped", "Skipped")));
        }

        list = list.OrderBy(i => i.Date).ToList();
        var chosen = nightId is { } id ? upcoming.FirstOrDefault(n => n.Id.Value == id) ?? await nights.GetAsync(new GameNightId(id), ct) : (upcoming.Count > 0 ? upcoming[0] : null);
        var detail = chosen is null ? null : await DetailAsync(chosen, zone, ct);
        return ApiResult<NightControlView>.Success(new NightControlView(settings.Name, settings.TimeZone, list, detail));
    }

    /// <summary>Close, open, reopen or extend a phase.</summary>
    public async Task<ApiResult<NightControlView>> ChangeAsync(Guid nightId, string kind, string action, DateTimeOffset? until, CancellationToken ct)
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
            if (action == "reopen" && await seating.GetPublishedAsync(night, ct) is not null)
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

        return refused is null ? await GetAsync(nightId, ct) : ApiResult<NightControlView>.Fail(refused);
    }

    private async Task<NightDetailView> DetailAsync(GameNightDto night, TimeZoneInfo zone, CancellationToken ct)
    {
        string Local(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, zone).ToString("dddd d MMM, HH:mm", En);

        var selectionPhases = await selection.GetPhasesAsync(night.Id, ct);
        var offered = await selection.GetOfferedGamesAsync(night.Id, ct);
        // Only people coming count as having picked; a host's default picks count as theirs (FR-016a).
        var coming = (await nights.GetRegistrationsAsync(night.Id, ct)).Select(r => r.PersonId).ToHashSet();
        var ballots = (await selection.GetBallotsAsync(night.Id, ct)).Where(b => coming.Contains(b.PersonId)).ToList();
        var published = await seating.GetPublishedAsync(night.Id, ct) is not null;
        var hosts = offered.SelectMany(o => o.Hosts.Select(h => h.Host)).Distinct().Count();

        string When(PhaseStateDto state, DateTimeOffset? opens, DateTimeOffset? closes) => state switch
        {
            PhaseStateDto.Open => closes is { } c ? $"Closes {Local(c)}" : "Open until you close it",
            PhaseStateDto.Pending => opens is { } o ? $"Opens {Local(o)}" : "Opens when the phase before it closes",
            _ => closes is { } c2 ? $"Closed {Local(c2)}" : "Closed",
        };

        // The nominations phase, by the role the night's mode gives it, never by a phase id.
        var nominating = ModePhase.WithRole(await selection.GetPhaseListAsync(night.Id, ct), PhaseRole.Nominating);

        var list = selectionPhases.Select(p => new PhaseControlView(
            p.Kind, PhaseName(p.Kind, nominating), p.State.ToString(), p.OpensAt, p.ClosesAt, When(p.State, p.OpensAt, p.ClosesAt),
            p.Kind == nominating
                ? $"{hosts} {(hosts == 1 ? "host" : "hosts")} offered {offered.Count} {(offered.Count == 1 ? "game" : "games")}"
                : $"{ballots.Count(b => b.Ranks.Count > 0)} of {night.Registered} have picked",
            p.Locked)).ToList();

        return new NightDetailView(night.Id.Value, night.Name, night.Date, night.StartTime, night.ClosingTime, night.Venue, night.Capacity,
            night.Registered, night.SeriesId is null, published, list);
    }

    /// <summary>The words a person sees for a phase: the night's nominations phase is the host call, the other the vote.</summary>
    private static string PhaseName(string kind, string? nominating) => kind == nominating ? "Host call" : "Voting";

    private async Task<PersonId?> OrganiserAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is { } me && await membership.GetRoleAsync(me, ct) == RoleDto.Organiser ? me : null;
}
