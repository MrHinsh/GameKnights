using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;

namespace GameKnights.GameNights.Application;

/// <summary>
/// Set the club's phase schedule (#117); organisers only. It may name only the phases the club's selection mode declares,
/// and the reminders are checked as Club settings always has.
/// </summary>
internal sealed class SetClubPhaseSchedule(IGameNightRepository nights, IMembershipQueries membership, IOfferedNightStrategies? offered = null) : ISetClubPhaseSchedule
{
    public async Task<Result<string>> SetAsync(string schedule, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change the club's defaults.");
        }

        var rules = PhaseRules.Parse(schedule);
        if (rules.Count > 0 && offered is not null && PhaseRules.UnknownPhaseProblem(rules, await offered.PhasesOfAsync(null, ct)) is { } unknown)
        {
            return Refuse.NotFound("phase-not-found", unknown);
        }

        if (PhaseRules.ReminderProblem(rules) is { } reminders)
        {
            return Refuse.Invalid("reminders-invalid", reminders);
        }

        if (await nights.GetClubPhaseScheduleAsync(ct) is { } stored)
        {
            stored.Set(schedule);
        }
        else
        {
            nights.AddClubPhaseSchedule(ClubPhaseSchedule.Start(schedule));
        }

        await nights.SaveAsync(ct);
        return Result<string>.Ok(schedule);
    }
}

/// <summary>
/// The copy-first move (#117, FR-002): on the first start after the upgrade, Membership's phase schedule is copied into
/// GameNights' own unless GameNights already holds one. A second run changes nothing.
/// </summary>
internal sealed class CopyClubPhaseSchedule(IGameNightRepository nights, IMembershipQueries membership) : IUpgradeStep
{
    public async Task RunAsync(CancellationToken ct)
    {
        if (await nights.GetClubPhaseScheduleAsync(ct) is not null)
        {
            return;
        }

        nights.AddClubPhaseSchedule(ClubPhaseSchedule.Start((await membership.GetClubSettingsAsync(ct)).PhaseSchedule ?? ""));
        await nights.SaveAsync(ct);
    }
}

internal static class ClubSchedule
{
    /// <summary>The club's phase schedule, GameNights' own (#117); empty when none is set.</summary>
    public static async Task<string> TextAsync(IGameNightRepository nights, CancellationToken ct) =>
        (await nights.GetClubPhaseScheduleAsync(ct))?.Schedule ?? "";
}
