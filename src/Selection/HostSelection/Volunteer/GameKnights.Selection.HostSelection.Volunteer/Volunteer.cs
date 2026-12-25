using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.HostSelection.Volunteer;

/// <summary>Open host call's settings. It has none yet: any member, with or without an account, may nominate games while the host call is open.</summary>
public sealed record VolunteerSettings;

/// <summary>
/// Open host call (built as Volunteer, NM-27): any club member, name-only through the club's link or signed in, may nominate games
/// while the host call is open; an organiser may add a host at any time except on a cancelled night. Only someone the club doesn't
/// know as a member (an account that hasn't joined) is refused.
/// </summary>
public sealed class Volunteer : IHostSelectionPolicy
{
    public string Name => "Volunteer";

    public OptionDescription Description { get; } = new(
        "Open host call",
        "Any member, with or without an account, can put themselves forward to host while the host call is open; organisers can add a host at any time, except on a cancelled night.",
        ["Host call: opens when the game night opens, closes on the club's host-call deadline"]);

    public Type SettingsType => typeof(VolunteerSettings);

    /// <summary>"Nominations open", when the phase it runs (the host call) opens.</summary>
    public IReadOnlyList<PhaseMessage> Messages { get; } =
    [
        new("NominationsOpen", PhaseMessageTrigger.Opened,
            "Nominations are open for {day}",
            "Hosting a game at {club} on {day}? Nominate what you'll bring{?by} by {by}{/by}.",
            "Nominate games", PhaseMessageLink.Nominate,
            "Nominations open", "When the Host call opens and hosts can put games forward", 0),
    ];
    public Refusal? MayHost(HostCandidate candidate, SelectionClubSettings club)
    {
        if (!candidate.IsMember)
        {
            return Refuse.Forbidden("members-only", "Join the club through its link, or sign in, to nominate games.");
        }

        return !candidate.IsOrganiser && !candidate.HostCallOpen
            ? Refuse.Conflict("host-call-closed", "Nominations are closed for this game night.")
            : null;
    }
}
