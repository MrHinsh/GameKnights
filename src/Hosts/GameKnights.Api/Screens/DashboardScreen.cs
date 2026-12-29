using GameKnights.Selection.Modes.Democracy;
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

    /// <summary>The current night, for an organiser; anyone else is refused.</summary>
    private async Task<ApiResult<GameNightDto>> CurrentNightAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<GameNightDto>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        if (await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return ApiResult<GameNightDto>.Fail("organisers-only", "Only organisers can see the dashboard.");
        }

        return await nights.GetCurrentAsync(ct) is { } night
            ? ApiResult<GameNightDto>.Success(night)
            : ApiResult<GameNightDto>.Fail("night-not-found", "There's no game night scheduled.");
    }

    /// <summary>A time in the club's own time zone, as "Mon 19:00"; empty when there is none.</summary>
    private static Func<DateTimeOffset?, string> ClubTime(ClubSettingsDto settings)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        return at => at is { } a ? TimeZoneInfo.ConvertTime(a, zone).ToString("ddd HH:mm", En) : "";
    }

    /// <summary>Whether tables are published is read and given only when <paramref name="includeTablesPublished"/> asks.</summary>
    public async Task<ApiResult<DashboardView>> GetAsync(bool includeTablesPublished, CancellationToken ct)
    {
        var found = await CurrentNightAsync(ct);
        if (found.Value is not { } night)
        {
            return ApiResult<DashboardView>.Fail(found.Code!, found.Message!);
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var Local = ClubTime(settings);
        var phases = await selection.GetPhasesAsync(night.Id, ct);
        var offered = await selection.GetOfferedGamesAsync(night.Id, ct);
        var picked = await selection.GetPeopleWhoHaveChosenAsync(night.Id, ct);
        bool? published = includeTablesPublished ? (await seating.GetNightsWithPublishedTablesAsync([night.Id], ct)).Contains(night.Id) : null;

        var stages = phases.Select(p => new StageView(
            p.Kind == Democracy.HostCall ? "Host call" : Democracy.Voting,
            p.State.ToString(),
            p.State == PhaseStateDto.Open ? (p.ClosesAt is null ? "until you close it" : $"closes {Local(p.ClosesAt)}")
                : p.State == PhaseStateDto.Pending ? (p.OpensAt is null ? "when the step before closes" : $"opens {Local(p.OpensAt)}") : null)).ToList();

        var reminder = await ReminderAsync(night, phases, settings, Local, ct);
        return ApiResult<DashboardView>.Success(new DashboardView(
            night.Id.Value, settings.Name, night.Date, night.StartTime, night.Venue,
            stages, (await nights.GetRegistrationsAsync(night.Id, ct)).Count, night.Capacity, offered.Count,
            picked.Count, reminder,
            offered.SelectMany(o => o.Hosts).Select(h => h.Host).Distinct().Count(), published));
    }

    /// <summary>The WhatsApp reminder: the night, the open link and the next deadline (FR-029).</summary>
    public async Task<ApiResult<string>> ReminderTextAsync(GameNightId nightId, CancellationToken ct)
    {
        var found = await CurrentNightAsync(ct);
        if (found.Value is not { } night || night.Id != nightId)
        {
            return ApiResult<string>.Fail(found.Code ?? "not-current", found.Message ?? "Reminders are for the current game night.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        return ApiResult<string>.Success(await ReminderAsync(night, await selection.GetPhasesAsync(night.Id, ct), settings, ClubTime(settings), ct));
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
