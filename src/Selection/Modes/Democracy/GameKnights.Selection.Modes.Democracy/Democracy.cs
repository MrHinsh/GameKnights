using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.Modes.Democracy;

/// <summary>
/// Democracy's settings: the option it uses for each stage. Nothing is scored at voting time: the
/// table building strategy on Build tables reads the ballots (Seating).
/// </summary>
public sealed record DemocracySettings(
    string HostSelection = "Volunteer",
    string GameOffering = "HostPicks",
    string ParticipantChoice = "RankedChoice");

/// <summary>
/// The preset the club has always run: hosts volunteer, each host picks the games they offer,
/// participants rank them, and the organiser builds the tables from the votes.
/// </summary>
public sealed class Democracy : ISelectionMode
{
    private static readonly DemocracySettings Defaults = new();

    public string Name => "Democracy";

    public OptionDescription Description { get; } = new(
        "Democracy",
        "Hosts volunteer and pick the games they'll bring, everyone coming ranks the games they want to play, and the votes decide which games run.",
        ["Host call", "Voting"]);

    public Type SettingsType => typeof(DemocracySettings);

    public SelectionStages Stages(SelectionClubSettings club) =>
        new(Defaults.HostSelection, Defaults.GameOffering, Defaults.ParticipantChoice);
}
