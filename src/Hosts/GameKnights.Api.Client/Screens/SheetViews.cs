using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Client.Screens;

// Sheet view (#113): a Democracy night laid out like the club's sign-up sheet, composed in one call by the API's
// SheetViewScreen (data-model.md "Composed view"). It reads and shows the night's existing sign-ups, picks and
// nominations; it adds no fact of its own. "Participant" is the screen's label; the system's own word is attendee.

/// <summary>
/// The composed Sheet view: the night, every card (to everyone, with <c>IsMine</c> on the caller's own), the
/// reserves, the nominations, the published tables (or none yet), the Useful links text, the view settings and
/// what the caller may do now.
/// </summary>
public sealed record SheetView(
    SheetNightView Night,
    IReadOnlyList<SheetParticipantView> Participants,
    IReadOnlyList<PersonView> Reserves,
    IReadOnlyList<SheetHostView> Hosts,
    IReadOnlyList<PublicTableView>? Tables,
    IReadOnlyList<SheetLinkView> Links,
    SheetViewSettings ViewSettings,
    SheetPhaseView MyPhase,
    Guid? SignedInAs = null,
    int MaxRanks = 3)
{
    /// <summary>
    /// Places are kept for the Reserves List (FR-008): the night is full, or anyone is on the list (after voting closes a
    /// freed place waits for a reserve). Then the list shows and "+ Join the reserves" replaces "+ Attending this week".
    /// </summary>
    public bool KeptForReserves => Night.Full || Reserves.Count > 0;

    /// <summary>The Tables column is filled only once the tables are published.</summary>
    public bool TablesPublished => Tables is not null;
}

/// <summary>The bare hero's facts: no buttons (the sheet's own cards sign up, pick and nominate).</summary>
public sealed record SheetNightView(
    Guid GameNightId, string ClubName, string? Name, DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue,
    int? Capacity, int Registered, bool Cancelled = false)
{
    /// <summary>Full only when a sign-up limit is set and reached; then "+ Join the reserves" replaces "+ Attending this week".</summary>
    public bool Full => Capacity is { } limit && Registered >= limit;
}

/// <summary>One Participant card: the person's name, their picks by place (1st to 3rd, null where a place is empty) and the games they ticked "Also happy to play".</summary>
public sealed record SheetParticipantView(
    Guid Id, string Name, bool IsMine, IReadOnlyList<GameView?> Picks, IReadOnlyList<GameView> AlsoHappyToPlay, bool Hosting = false);

/// <summary>One Host card: the host and up to three games they nominated, each with its player range.</summary>
public sealed record SheetHostView(Guid PersonId, string Name, bool IsMine, IReadOnlyList<SheetNominationView> Games);

public sealed record SheetNominationView(Guid NominationId, GameView Game, int MinPlayers, int MaxPlayers);

/// <summary>A Useful links block: its title and description, text only (nothing on the sheet leads off it).</summary>
public sealed record SheetLinkView(string Title, string Description);

/// <summary>The caller's effective view (their own, else the club's Default view) and whether the view line shows.</summary>
public sealed record SheetViewSettings(DemocracyView EffectiveView, bool ShowViewSwitch);

/// <summary>
/// Whether voting and the host call are open now; when a cell is read only, the reason shown in its popup; and whether
/// the night is not open for sign-up yet (its Host call has not started, FR-055d), when the sheet offers no sign-up.
/// </summary>
public sealed record SheetPhaseView(bool VotingOpen, bool HostCallOpen, string? ReadOnlyReason = null, bool NotOpenYet = false);
