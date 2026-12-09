using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.HostSelection.Volunteer;

/// <summary>Volunteer's settings. It has none yet: any member may volunteer while the host call is open.</summary>
public sealed record VolunteerSettings;

/// <summary>
/// Hosts volunteer: any club member may offer to host while the host call is open; an organiser may
/// add a host at any time.
/// </summary>
public sealed class Volunteer : IHostSelectionPolicy
{
    public string Name => "Volunteer";

    public OptionDescription Description { get; } = new(
        "Volunteer",
        "Any member can volunteer to host while the host call is open; organisers can add a host at any time.",
        ["Host call: opens when the game night opens, closes on the club's host-call deadline"]);

    public Type SettingsType => typeof(VolunteerSettings);

    public Refusal? MayHost(HostCandidate candidate, SelectionClubSettings club)
    {
        if (!candidate.IsMember)
        {
            return Refuse.Forbidden("members-only", "Sign in as a club member to nominate games.");
        }

        return !candidate.IsOrganiser && !candidate.HostCallOpen
            ? Refuse.Conflict("host-call-closed", "Nominations are closed for this game night.")
            : null;
    }
}
