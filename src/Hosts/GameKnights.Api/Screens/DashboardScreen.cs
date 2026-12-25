using System.Globalization;
using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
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
        // The phases each line is about, by the role the night's mode gives each, never by a phase id.
        var list = await selection.GetPhaseListAsync(night.Id, ct);
        var roles = (Nominating: ModePhase.WithRole(list, PhaseRole.Nominating), Balloting: ModePhase.WithRole(list, PhaseRole.Balloting));

        var stages = phases.Select(p => new StageView(
            p.Kind == roles.Nominating ? "Host call" : "Voting",
            p.State.ToString(),
            p.State == PhaseStateDto.Open ? (p.ClosesAt is null ? "until you close it" : $"closes {Local(p.ClosesAt)}")
                : p.State == PhaseStateDto.Pending ? (p.OpensAt is null ? "when the step before closes" : $"opens {Local(p.OpensAt)}") : null)).ToList();

        var reminder = await ReminderAsync(night, phases, roles, Local, ct);
        return ApiResult<DashboardView>.Success(new DashboardView(
            night.Id.Value, settings.Name, night.Date, night.StartTime, night.Venue,
            stages, published, night.Registered, night.Capacity, offered.Count,
            ballots.Count(b => b.Ranks.Count > 0), reminder,
            offered.SelectMany(o => o.Hosts).Select(h => h.Host).Distinct().Count()));
    }

    /// <summary>The WhatsApp reminder: the night, the open link and the next deadline (FR-029).</summary>
    public async Task<ApiResult<string>> ReminderTextAsync(GameNightId nightId, CancellationToken ct)
    {
        var view = await GetAsync(ct);
        return view.Ok && view.Value!.GameNightId == nightId.Value
            ? ApiResult<string>.Success(view.Value.WhatsAppReminder)
            : ApiResult<string>.Fail(view.Code ?? "not-current", view.Message ?? "Reminders are for the current game night.");
    }

    private async Task<string> ReminderAsync(GameNightDto night, IReadOnlyList<PhaseDto> phases, (string? Nominating, string? Balloting) roles, Func<DateTimeOffset?, string> local, CancellationToken ct)
    {
        var day = night.Date.ToString("ddd d MMM", En);
        var open = phases.FirstOrDefault(p => p.State == PhaseStateDto.Open);
        var next = open switch
        {
            { } v when v.Kind == roles.Balloting => v.ClosesAt is null ? "Add your name and picks; voting is open now." : $"Add your name and picks; voting closes {local(v.ClosesAt)}.",
            { } h when h.Kind == roles.Nominating => h.ClosesAt is null ? "Hosting? Nominate your games now." : $"Hosting? Nominate your games by {local(h.ClosesAt)}.",
            _ => "Add your name if you're coming.",
        };
        var link = open is not null && open.Kind == roles.Nominating ? links.HostCall() : await links.ClubLinkAsync(night.Id, ct);
        return $"Game night {day}, {night.StartTime.ToString("HH:mm", En)} at {night.Venue}. {next} {link}";
    }
}
