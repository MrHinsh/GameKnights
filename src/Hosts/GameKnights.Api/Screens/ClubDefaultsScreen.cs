using GameKnights.Api.Auth;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Api.Screens;

/// <summary>
/// Club defaults (design board 11, FR-008): the starting values for every new night, the selection mode,
/// the table building strategy Build tables opens with and the points per rank. Composes Membership's
/// settings with the options Selection and Seating offer; organisers only.
/// </summary>
public sealed class ClubDefaultsScreen(
    IMembershipQueries membership,
    IChangeClubSettings change,
    OptionRegistry<ISelectionMode> modes,
    OptionRegistry<ITableBuildingStrategy> strategies,
    CurrentMember current)
{
    public async Task<ApiResult<ClubDefaultsView>> GetAsync(CancellationToken ct)
    {
        if (await OrganiserAsync(ct) is { } refused)
        {
            return OpenLinkScreen.Fail<ClubDefaultsView>(refused);
        }

        return ApiResult<ClubDefaultsView>.Success(View(await membership.GetClubSettingsAsync(ct)));
    }

    public async Task<ApiResult<ClubDefaultsView>> SaveAsync(ClubDefaultsView body, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return ApiResult<ClubDefaultsView>.Fail("sign-in-required", "Sign in as an organiser first.");
        }

        if (body.SelectionMode is { } mode && !modes.All.Any(m => string.Equals(m.Name, mode, StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResult<ClubDefaultsView>.Fail("mode-unavailable", $"'{mode}' isn't a selection mode this club offers.");
        }

        if (body.TableBuilding is { } strategy && !strategies.All.Any(s => string.Equals(s.Name, strategy, StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResult<ClubDefaultsView>.Fail("strategy-unavailable", $"'{strategy}' isn't a table building strategy this club offers.");
        }

        if (GameKnights.GameNights.Contracts.PhaseRules.ReminderProblem(GameKnights.GameNights.Contracts.PhaseRules.Parse(body.PhaseSchedule ?? "")) is { } reminders)
        {
            return ApiResult<ClubDefaultsView>.Fail("reminders-invalid", reminders);
        }

        var done = await change.ChangeAsync(new ClubSettingsChange(
            Name: body.ClubName, Venue: body.Venue, ClosingTime: body.ClosingTime, TimeZone: string.IsNullOrWhiteSpace(body.TimeZone) ? null : body.TimeZone.Trim(),
            MeetingDay: body.MeetingDay, StartTime: body.StartTime, ClearMeetingDay: body.MeetingDay is null, ClearStartTime: body.StartTime is null,
            Tables: body.Tables ?? 0, Capacity: body.Capacity ?? 0, PhaseSchedule: body.PhaseSchedule ?? "",
            SelectionMode: body.SelectionMode is { } m ? modes.Get(m).Name : null,
            TableBuilding: body.TableBuilding is { } t ? strategies.Get(t).Name : null,
            Borda: body.Points, NewcomerNights: body.NewcomerNights), me, ct);
        return done.IsSuccess ? ApiResult<ClubDefaultsView>.Success(View(done.Value!)) : OpenLinkScreen.Fail<ClubDefaultsView>(done.Refusal!);
    }

    private ClubDefaultsView View(ClubSettingsDto s) => new(
        s.Name, s.Venue, s.ClosingTime, s.Tables, s.Capacity, s.PhaseSchedule,
        s.SelectionMode, s.TableBuilding, s.Borda, s.NewcomerNights,
        modes.All.Select(m => new OptionChoiceView(m.Name, m.Description.Name, m.Description.HowItWorks)).ToList(),
        strategies.All.Select(x => new OptionChoiceView(x.Name, x.Description.Name, x.Description.HowItWorks)).ToList(),
        s.MeetingDay, s.StartTime, MaxRanks: s.MaxRanks, TimeZone: s.TimeZone);

    private async Task<Refusal?> OrganiserAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is not { } me ? Refuse.Forbidden("sign-in-required", "Sign in as an organiser first.")
        : await membership.GetRoleAsync(me, ct) != RoleDto.Organiser ? Refuse.Forbidden("organisers-only", "Only organisers can change the club's defaults.")
        : null;
}
