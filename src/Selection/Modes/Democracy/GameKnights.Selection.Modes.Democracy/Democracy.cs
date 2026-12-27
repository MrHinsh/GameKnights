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
/// The preset the club has always run: an open host call where hosts nominate the games they bring,
/// participants rank them, and the organiser builds the tables from the votes.
/// </summary>
public sealed class Democracy : ISelectionMode
{
    private static readonly DemocracySettings Defaults = new();

    public string Name => "Democracy";

    public OptionDescription Description { get; } = new(
        "Democracy",
        "Hosts nominate the games they'll bring in an open host call, everyone coming ranks the games they want to play, and the votes decide which games run.",
        []); // its phases are declared once, in Phases

    public Type SettingsType => typeof(DemocracySettings);

    /// <summary>People rank the games offered in order: Pick adds the next place.</summary>
    public bool PicksFillInOrder => true;

    public SelectionStages Stages(SelectionClubSettings club) =>
        new(Defaults.HostSelection, Defaults.GameOffering, Defaults.ParticipantChoice);

    /// <summary>
    /// The host call (the nominations), run by host selection, then voting (the ballot), run by participant choice; the
    /// stored and API names never change.
    /// </summary>
    public IReadOnlyList<ModePhase> Phases(SelectionClubSettings club) =>
        [new(HostCall, SelectionStage.HostSelection, PhasePurpose.HostCall), new(Voting, SelectionStage.ParticipantChoice, PhasePurpose.Voting)];

    /// <summary>The host call's id.</summary>
    public const string HostCall = "HostCall";

    /// <summary>Voting's id.</summary>
    public const string Voting = "Voting";
}

