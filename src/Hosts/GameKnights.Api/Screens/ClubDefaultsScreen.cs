using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Api.Screens;

/// <summary>
/// Club defaults (design board 11, FR-008): the starting values for every new night, the selection mode,
/// the table building strategy Build tables opens with and the points per rank. Composes the owners (#117):
/// Seating's table building defaults, Selection's default mode, GameNights' phase schedule and Membership's
/// settings, with the options Selection and Seating offer; organisers only. A save checks every value before it
/// writes any, then writes the owners and Membership's copy last (kept until a later release drops it).
/// </summary>
public sealed class ClubDefaultsScreen(
    IMembershipQueries membership,
    IChangeClubSettings change,
    ISeatingQueries seating,
    ISetClubTableBuildingDefaults setTableBuilding,
    ISelectionQueries selection,
    ISetClubSelectionDefaults setSelection,
    IGameNightQueries nights,
    ISetClubPhaseSchedule setSchedule,
    IOfferedNightStrategies offered,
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

        return ApiResult<ClubDefaultsView>.Success(await ViewAsync(await membership.GetClubSettingsAsync(ct), ct));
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

        var schedule = PhaseRules.Parse(body.PhaseSchedule ?? "");
        if (schedule.Count > 0 && PhaseRules.UnknownPhaseProblem(schedule, await offered.PhasesOfAsync(body.SelectionMode, ct)) is { } unknown)
        {
            return ApiResult<ClubDefaultsView>.Fail("phase-not-found", unknown);
        }

        if (PhaseRules.ReminderProblem(schedule) is { } reminders)
        {
            return ApiResult<ClubDefaultsView>.Fail("reminders-invalid", reminders);
        }

        var settings = new ClubSettingsChange(
            Name: body.ClubName, Venue: body.Venue, ClosingTime: body.ClosingTime, TimeZone: string.IsNullOrWhiteSpace(body.TimeZone) ? null : body.TimeZone.Trim(),
            MeetingDay: body.MeetingDay, StartTime: body.StartTime, ClearMeetingDay: body.MeetingDay is null, ClearStartTime: body.StartTime is null,
            Tables: body.Tables ?? 0, Capacity: body.Capacity ?? 0, PhaseSchedule: body.PhaseSchedule ?? "",
            SelectionMode: body.SelectionMode is { } m ? modes.Get(m).Name : null,
            TableBuilding: body.TableBuilding is { } t ? strategies.Get(t).Name : null,
            Borda: body.Points, NewcomerNights: body.NewcomerNights,
            // #113: how Democracy nights are presented to anyone with no choice of their own, and whether the switch is offered; null keeps each.
            NightPresentation: body.NightPresentation, OfferNightPresentationChoice: body.OfferNightPresentationChoice);
        // Every value is checked before any is written (#117, FR-004): Membership's own checks, in its order.
        if (await membership.GetRoleAsync(me, ct) != RoleDto.Organiser)
        {
            return OpenLinkScreen.Fail<ClubDefaultsView>(Refuse.Forbidden("organisers-only", "Only organisers can change club settings."));
        }

        if (MembershipProblem(settings) is { } invalid)
        {
            return OpenLinkScreen.Fail<ClubDefaultsView>(invalid);
        }

        var was = await seating.GetClubTableBuildingDefaultsAsync(ct);
        var tableBuilding = new ClubTableBuildingDefaults(
            settings.TableBuilding ?? was.TableBuilding,
            body.Points is { } p ? new PointsPerRank(p.First, p.Second, p.Third, p.Ok) : was.Points,
            body.NewcomerNights ?? was.NewcomerNights);
        if (Refused((await setTableBuilding.SetAsync(tableBuilding, me, ct)).Refusal) is { } a)
        {
            return a;
        }

        if (settings.SelectionMode is { } chosen && Refused((await setSelection.SetAsync(chosen, me, ct)).Refusal) is { } b)
        {
            return b;
        }

        if (Refused((await setSchedule.SetAsync(settings.PhaseSchedule!, me, ct)).Refusal) is { } c)
        {
            return c;
        }

        var done = await change.ChangeAsync(settings, me, ct);
        return done.IsSuccess ? ApiResult<ClubDefaultsView>.Success(await ViewAsync(done.Value!, ct)) : OpenLinkScreen.Fail<ClubDefaultsView>(done.Refusal!);

        static ApiResult<ClubDefaultsView>? Refused(Refusal? r) => r is null ? null : OpenLinkScreen.Fail<ClubDefaultsView>(r);
    }

    /// <summary>The checks Membership makes on the values this screen sends (MembershipApplication Apply), with its words.</summary>
    private static Refusal? MembershipProblem(ClubSettingsChange c)
    {
        if (c.Tables is < 1 or > 100 || c.Capacity is < 0 || c.NewcomerNights is < 0 or > 52)
        {
            return Refuse.Invalid("settings-out-of-range", "One of the settings is outside its allowed range.");
        }

        if (c.Borda is { } w && new[] { w.First, w.Second, w.Third, w.Ok }.Any(v => v < 0))
        {
            return Refuse.Invalid("points-invalid", "Points can't be negative.");
        }

        if (c.SelectionMode is { Length: 0 or > 64 } || c.TableBuilding is { Length: 0 or > 64 })
        {
            return Refuse.Invalid("option-invalid", "Choose one of the options offered.");
        }

        if (c.NightPresentation is { } presentation && !Enum.IsDefined(presentation))
        {
            return Refuse.Invalid("presentation-unknown", "Choose Sheet view or Night page.");
        }

        return c.TimeZone is not null && !TimeZoneInfo.TryFindSystemTimeZoneById(c.TimeZone, out _)
            ? Refuse.Invalid("time-zone", $"Unknown time zone \"{c.TimeZone}\".")
            : null;
    }

    private async Task<ClubDefaultsView> ViewAsync(ClubSettingsDto s, CancellationToken ct)
    {
        var tableBuilding = await seating.GetClubTableBuildingDefaultsAsync(ct);
        var points = tableBuilding.Points;
        return new(
            s.Name, s.Venue, s.ClosingTime, s.Tables, s.Capacity, await nights.GetClubPhaseScheduleAsync(ct),
            await selection.GetClubSelectionModeAsync(ct), tableBuilding.TableBuilding, new BordaWeights(points.First, points.Second, points.Third, points.Ok),
            tableBuilding.NewcomerNights,
            modes.All.Select(m => new OptionChoiceView(m.Name, m.Description.Name, m.Description.HowItWorks,
                m.Phases(new SelectionClubSettings { Mode = m.Name }).Select(p => new SelectionModePhaseView(p.Id, p.Purpose.ToString())).ToList())).ToList(),
            strategies.All.Select(x => new OptionChoiceView(x.Name, x.Description.Name, x.Description.HowItWorks)).ToList(),
            s.MeetingDay, s.StartTime, MaxRanks: s.MaxRanks, TimeZone: s.TimeZone,
            NightPresentation: s.NightPresentation, OfferNightPresentationChoice: s.OfferNightPresentationChoice);
    }

    private async Task<Refusal?> OrganiserAsync(CancellationToken ct) =>
        await current.GetPersonIdAsync() is not { } me ? Refuse.Forbidden("sign-in-required", "Sign in as an organiser first.")
        : await membership.GetRoleAsync(me, ct) != RoleDto.Organiser ? Refuse.Forbidden("organisers-only", "Only organisers can change the club's defaults.")
        : null;
}
