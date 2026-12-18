using GameKnights.Selection.Modes.Democracy;
using System.Globalization;
using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Api.Client.Screens;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Api.Client;

namespace GameKnights.Api.Screens;

/// <summary>
/// The organiser dashboard (FR-029): where the current night stands, the counts, and the WhatsApp
/// reminder text to paste into the group. Composes GameNights, Selection, Seating and Membership.
/// </summary>
public sealed class DashboardScreen(
    IGameNightQueries nights,
    ISelectionQueries selection,
    ISeatingQueries seating,
    IMembershipQueries membership,
    IMessageLinks links,
    IPeopleQueries people,
    IScheduleNights schedule,
    TimeProvider clock,
    CurrentMember current)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-GB");

    public async Task<ApiResult<DashboardView>> GetAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<DashboardView>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        if (await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return ApiResult<DashboardView>.Fail("organisers-only", "Only organisers can see the dashboard.");
        }

        if (await nights.GetCurrentAsync(ct) is not { } night)
        {
            return ApiResult<DashboardView>.Fail("no-game-night", "There's no game night scheduled.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        string Local(DateTimeOffset? at) => at is { } a ? TimeZoneInfo.ConvertTime(a, zone).ToString("ddd HH:mm", En) : "";

        var phases = await selection.GetPhasesAsync(night.Id, ct);
        var offered = await selection.GetOfferedGamesAsync(night.Id, ct);
        var ballots = await selection.GetBallotsAsync(night.Id, ct);
        var published = await seating.GetPublishedAsync(night.Id, ct) is not null;

        var stages = phases.Select(p => new StageView(
            p.Kind == Democracy.HostCall ? "Host call" : Democracy.Voting,
            p.State.ToString(),
            p.State == PhaseStateDto.Open ? (p.ClosesAt is null ? "until you close it" : $"closes {Local(p.ClosesAt)}")
                : p.State == PhaseStateDto.Pending ? (p.OpensAt is null ? "when the step before closes" : $"opens {Local(p.OpensAt)}") : null)).ToList();

        var reminder = await ReminderAsync(night, phases, settings, Local, ct);
        return ApiResult<DashboardView>.Success(new DashboardView(
            night.Id.Value, settings.Name, night.Date, night.StartTime, night.Venue,
            stages, published, night.Registered, night.Capacity, offered.Count,
            ballots.Count(b => b.Ranks.Count > 0), reminder,
            offered.SelectMany(o => o.Hosts).Select(h => h.Host).Distinct().Count(),
            Summary(night, phases), TableBuilding(phases, published),
            await NameOnlyMatchesAsync(ct), await NextNightsAsync(night, me, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime), ct)));
    }

    /// <summary>The reminder as Organise shows it (Organise.html): what is open and what to do, without the link.</summary>
    private static string Summary(GameNightDto night, IReadOnlyList<PhaseDto> phases)
    {
        var day = night.Date.ToString("dddd d MMMM", En);
        return phases.FirstOrDefault(p => p.State == PhaseStateDto.Open) switch
        {
            { Kind: Democracy.Voting } => $"Voting is open for {day}. Open the club link to pick your games.",
            { Kind: Democracy.HostCall } => $"Nominations are open for {day}. Open the club link to offer a game.",
            _ => $"Game night {day}. Open the club link to say you're coming.",
        };
    }

    /// <summary>Where table building stands ("Not open yet · opens when voting closes"), from the phases and the published tables.</summary>
    private static string TableBuilding(IReadOnlyList<PhaseDto> phases, bool published) =>
        published ? "Tables published"
        : phases.Any(p => p.State != PhaseStateDto.Closed) ? "Not open yet · opens when voting closes"
        : "Open now";

    /// <summary>How many name-only members have a name that starts like an account's name: those Members can merge.</summary>
    private async Task<int> NameOnlyMatchesAsync(CancellationToken ct)
    {
        var accounts = await people.GetAccountsAsync(ct);
        var nameOnly = await people.GetNameOnlyMembersAsync(ct);
        return nameOnly.Count(n => NameSuggestions.Match(accounts, a => a.DisplayName, n.DisplayName).Any());
    }

    /// <summary>The next two nights after the current one, each with its series' dates skipped from today up to it (each date shown once).</summary>
    private async Task<IReadOnlyList<NextNightView>> NextNightsAsync(GameNightDto current, PersonId me, DateOnly today, CancellationToken ct)
    {
        var upcoming = (await nights.GetUpcomingAsync(ct)).Where(n => n.Id != current.Id && n.Status == GameNightStatusDto.Open && n.Date > current.Date).Take(2).ToList();
        var series = (await schedule.ListSeriesAsync(me, ct)).Value ?? [];
        var shown = new HashSet<DateOnly>();
        var list = new List<NextNightView>();
        foreach (var n in upcoming)
        {
            var skipped = series.FirstOrDefault(s => s.Id == n.SeriesId)?.SkippedDates
                .Where(d => d >= today && d < n.Date && shown.Add(d)).Order().ToList() ?? [];
            list.Add(new NextNightView(n.Id.Value, n.Date, n.Venue, n.SeriesId is null, skipped));
        }

        return list;
    }

    /// <summary>The WhatsApp reminder: the night, the open link and the next deadline (FR-029).</summary>
    public async Task<ApiResult<string>> ReminderTextAsync(GameNightId nightId, CancellationToken ct)
    {
        var view = await GetAsync(ct);
        return view.Ok && view.Value!.GameNightId == nightId.Value
            ? ApiResult<string>.Success(view.Value.WhatsAppReminder)
            : ApiResult<string>.Fail(view.Code ?? "not-current", view.Message ?? "Reminders are for the current game night.");
    }

    private async Task<string> ReminderAsync(GameNightDto night, IReadOnlyList<PhaseDto> phases, ClubSettingsDto settings, Func<DateTimeOffset?, string> local, CancellationToken ct)
    {
        var day = night.Date.ToString("ddd d MMM", En);
        var open = phases.FirstOrDefault(p => p.State == PhaseStateDto.Open);
        var next = open switch
        {
            { Kind: Democracy.Voting } v => v.ClosesAt is null ? "Add your name and picks; voting is open now." : $"Add your name and picks; voting closes {local(v.ClosesAt)}.",
            { Kind: Democracy.HostCall } h => h.ClosesAt is null ? "Hosting? Nominate your games now." : $"Hosting? Nominate your games by {local(h.ClosesAt)}.",
            _ => "Add your name if you're coming.",
        };
        var link = open?.Kind == Democracy.HostCall ? links.HostCall() : await links.ClubLinkAsync(night.Id, ct);
        return $"Game night {day}, {night.StartTime.ToString("HH:mm", En)} at {night.Venue}. {next} {link}";
    }
}
