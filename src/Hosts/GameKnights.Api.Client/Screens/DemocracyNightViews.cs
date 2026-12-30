using System.Text.Json.Serialization;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Client.Screens;

// A Democracy night in one read (#113), composed by the API's DemocracyNightScreen. It
// reads the night's existing sign-ups, picks and nominations; it adds no fact of its own.

/// <summary>
/// The whole of a Democracy night: the night, everyone coming with what they chose (to everyone, with <c>IsCaller</c> on the
/// caller's own), the waiting list, the hosts and their nominations, the published tables (or none yet), how the night is
/// presented, and what the caller may do now. How it is presented, and the refusals, are left out of the answer unless asked for.
/// </summary>
/// <param name="NightPresentation">As the caller chose, else as the club does.</param>
/// <param name="NightOpened">False while the night is not open for sign-up yet (its Host call has not started, FR-055d).</param>
/// <param name="VotingOpen">Voting is open, on a night neither cancelled nor with its tables published.</param>
/// <param name="HostCallOpen">The host call is open, on a night neither cancelled nor with its tables published.</param>
/// <param name="MaxNominationsPerHost">The most games a host may bring on this night: a new nomination's number is from 1 to this; one moved by a merge can be higher.</param>
/// <param name="CallerId">The person asking: signed in, or the name this browser remembers; null when nobody is known.</param>
/// <param name="Refusals">The code each change would be refused with now; null where the caller may make it now. For a nomination
/// it does not cover the most games per host: at that limit a nomination with no number is refused nomination-limit, and one with a number in use replaces that game.</param>
public sealed record DemocracyNight(
    DemocracyNightFacts Night,
    IReadOnlyList<DemocracyNightParticipant> Participants,
    IReadOnlyList<PersonView> WaitingList,
    IReadOnlyList<DemocracyNightHost> Hosts,
    IReadOnlyList<PublicTableView>? Tables,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NightPresentation? NightPresentation,
    bool OfferNightPresentationChoice,
    bool NightOpened,
    bool VotingOpen,
    bool HostCallOpen,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DemocracyNightRefusals? Refusals,
    Guid? CallerId = null,
    int MaxRanks = 3,
    int MaxNominationsPerHost = 3)
{
    /// <summary>
    /// Places are kept for the waiting list (FR-008): the night is full, or anyone is on the list (after voting closes a
    /// freed place is kept for them).
    /// </summary>
    public bool MustWaitForPlace => NightPlaceRules.MustWaitForPlace(Night.Capacity, Night.Registered, WaitingList.Count);

    /// <summary>True once the tables are published.</summary>
    public bool TablesPublished => Tables is not null;
}

/// <summary>The night's own facts.</summary>
public sealed record DemocracyNightFacts(
    Guid GameNightId, string ClubName, string? Name, DateOnly Date, TimeOnly StartTime, TimeOnly ClosingTime, string Venue,
    int? Capacity, int Registered, bool Cancelled = false)
{
    /// <summary>Full only when a sign-up limit is set and reached.</summary>
    public bool Full => NightPlaceRules.IsFull(Capacity, Registered);
}

/// <summary>
/// Someone coming: their name, the games they ranked by place (1st to 3rd, null where a place is empty) and the other games they
/// marked OK; or <c>AnyGame</c>, when they will play any game in place of picks (FR-021), with
/// <c>PreferredComplexity</c> for how heavy ("Light", "Medium" or "Heavy"), null for no preference (FR-027).
/// <c>BallotUpdatedAt</c>: when their ballot was saved, null when none was (a host's untouched picks included).
/// </summary>
public sealed record DemocracyNightParticipant(
    Guid Id, string Name, bool IsCaller, IReadOnlyList<GameView?> Ranks, IReadOnlyList<GameView> OkGames, bool Hosting = false, bool AnyGame = false,
    string? PreferredComplexity = null, DateTimeOffset? BallotUpdatedAt = null);

/// <summary>A host and the games they nominated, by number.</summary>
public sealed record DemocracyNightHost(Guid PersonId, string Name, bool IsCaller, IReadOnlyList<DemocracyNightNomination> Nominations);

/// <summary>A nominated game with its player range and which of the host's games it is: its number stays when another goes (FR-019).</summary>
public sealed record DemocracyNightNomination(Guid NominationId, GameView Game, int MinPlayers, int MaxPlayers, int Number = 0);

/// <summary>The refusal code a change to the caller's ballot, or a nomination of theirs, would get now; null when they may make it now, whatever the most games per host then allows.</summary>
public sealed record DemocracyNightRefusals(string? Ballot, string? Nomination);
