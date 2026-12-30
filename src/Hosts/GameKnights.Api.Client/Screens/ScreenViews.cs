using System.Text.Json.Serialization;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Client.Screens;

// The views of screens composed across capabilities (GameKnights.Api's Screens). Each capability's own
// views are in its .Contracts project.

/// <summary>An offered game; Expansions and the host's player range come from the nomination(s) (FR-037), listed in Nominations.</summary>
public sealed record OfferedGameView(
    GameView Game, IReadOnlyList<string> HostNames, int RankedCount, bool FitsTheNight, IReadOnlyList<PickerView> PickedBy,
    IReadOnlyList<string>? Expansions = null, int? MinPlayers = null, int? MaxPlayers = null,
    string? Teaching = null, string? TutorialLink = null, bool HostsFirstChoice = false,
    IReadOnlyList<NightNomination>? Nominations = null);

/// <summary>
/// A night's offered games alone, by name, after any filter and search; OfferedTotal is how many the night offers without
/// them. MaxRanks, ShowOkMarks and ShowNoMarks say what picks the night takes.
/// </summary>
public sealed record OfferedGamesView(
    Guid GameNightId, DateOnly Date, bool VotingOpen, int MaxRanks, bool ShowOkMarks, bool ShowNoMarks, int OfferedTotal, IReadOnlyList<OfferedGameView> OfferedGames);

/// <summary>
/// What can be picked on a night: how many places a ballot has (MaxRanks), the night's selection mode, whether My picks fills
/// places in order (PicksFillInOrder), and the offered games by name.
/// </summary>
public sealed record OfferedGamesToPickView(int MaxRanks, string Mode, bool PicksFillInOrder, IReadOnlyList<OfferedGamesToPickView.Game> OfferedGames)
{
    public sealed record Game(Guid Id, string Name);
}

/// <summary>One host's nomination of an offered game: who hosts it and which of their games it is, by its number (#113, FR-019).</summary>
public sealed record NightNomination(Guid NominationId, string HostName, int Number, Guid HostId);

/// <summary>
/// One person coming, with their picks in order (FR-018, FR-032). <c>PicksAreDefault</c>: a host's picks
/// are still their own nominations, not yet changed (FR-016a); <c>Hosting</c>: they offered a game. <c>Places</c> holds each
/// pick in its own place, an all-zeros id where one is empty; <c>AnyGame</c>: they will play any game, in place of picks (FR-021), and
/// <c>PreferredComplexity</c> how heavy ("Light", "Medium" or "Heavy"), null for no preference (FR-027).
/// <c>BallotUpdatedAt</c>: when their ballot was saved, null when none was (a host's untouched picks included).
/// </summary>
public sealed record ParticipantView(
    Guid Id, string Name, bool HasAccount, IReadOnlyList<Guid> Picks, IReadOnlyList<Guid> Ok,
    bool PicksAreDefault = false, bool Hosting = false, IReadOnlyList<Guid>? No = null, IReadOnlyList<Guid>? Places = null, bool AnyGame = false,
    string? PreferredComplexity = null, DateTimeOffset? BallotUpdatedAt = null);

/// <summary>
/// The parts of a night given only when asked for: the waiting list, with whether the caller is on it and may join it; the
/// published tables; which marks the night takes; and how Democracy nights are presented to the caller.
/// </summary>
public sealed record NightParts(bool? IncludeWaitingList = null, bool? IncludeTables = null, bool? IncludeShownMarks = null, bool? IncludeNightPresentation = null)
{
    public static NightParts All { get; } = new(true, true, true, true);
}

/// <summary>
/// One night in full. The parts in <see cref="NightParts"/> are left out of the answer unless asked for. Tables are left out
/// too while none are published.
/// <para>A night opened (<c>openAs</c>) says how it opened (<c>OpensAs</c>) and how many tables are published, null until they
/// are. One that opens as the whole night gives its heading alone: who is coming, how many, their picks and the games offered
/// are left out, because Sheet view reads its own.</para>
/// </summary>
public sealed record OpenLinkView(
    Guid GameNightId,
    string ClubName,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int? Capacity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Registered,
    IReadOnlyList<PhaseView> Phases,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<OfferedGameView>? OfferedGames,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PersonView>? RegisteredPeople,
    int MaxRanks,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<ParticipantView>? Participants,
    Guid? SignedInAs,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PublicTableView>? Tables = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? ShowOkMarks = null,
    string? Name = null,
    int? TableCount = null,
    bool Cancelled = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? ShowNoMarks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PersonView>? WaitingList = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? CallerIsWaiting = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? CallerMayWait = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NightPresentation? NightPresentation = null,
    bool OfferNightPresentationChoice = true,
    string? Mode = null,
    int? OfferedTotal = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NightPresentation? OpensAs = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PublishedTableCount = null,
    bool PicksFillInOrder = true)
{
    /// <summary>Not open yet: its Host call has not started (FR-055d); the page shows it with no actions.</summary>
    public bool NotOpenYet => !Phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State != "Pending");

    public bool HostCallOpen => Phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State == "Open");

    public bool VotingOpen => Phases.Any(p => p.Purpose == PhasePurpose.Voting && p.State == "Open");
}

public sealed record SeatingView(
    Guid GameNightId,
    string ClubName,
    DateOnly Date,
    BuildTablesView Build,
    IReadOnlyList<SeatingTableView> Tables,
    IReadOnlyList<PersonView> Unseated,
    IReadOnlyList<int> TablesBelowMinimum,
    IReadOnlyList<PublicTableView> Preview,
    bool Published,
    bool HasUnpublishedChanges,
    DateTimeOffset? PublishedAt,
    string TablesLink,
    BoardView? Board = null,
    IReadOnlyList<NightOptionView>? Nights = null);

/// <summary>
/// One of the host's nominations: players default to BGG's range (AllowedMax is BGG's suggestion, higher when a chosen BGG expansion
/// supports more, not a limit); Available is BGG's expansion list less those already added (FR-037). NeedsTeach is how
/// many voters said they need a teach for the game, with no names (FR-016d, T170). Points are the game's points so far, from the
/// ballots with the night's points per rank (FR-016c, FR-022): the host sees them for their own games only. Number is which of the
/// host's games it is (FR-019); no other game's moves when one is withdrawn or marked preferred. NeedsTeach, Points and
/// TableTeachByDefault are left out unless asked for (includePoints).
/// </summary>
public sealed record MyNominationView(
    Guid NominationId, GameView Game, bool Preferred, int MinPlayers, int MaxPlayers, bool FitsTheNight,
    IReadOnlyList<string> Expansions, IReadOnlyList<ExpansionChoiceView> Available, int AllowedMax,
    string Teaching = "WatchVideo", string? TutorialLink = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? NeedsTeach = null,
    bool? TableTeach = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? TableTeachByDefault = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Points = null,
    int Number = 0)
{
    /// <summary>Whether this table gets table teach: the host's switch, else the club's policy (FR-046a, T221); left out when only the policy says and it wasn't asked for.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? TableTeachOn => TableTeach ?? TableTeachByDefault;
}

/// <summary>The organiser members screen: the club link (to copy or reset), accounts and name-only members.</summary>
/// <summary>The club's one link, as a path (/n/{link}).</summary>
public sealed record ClubLinkView(string Link);

public sealed record MembersView(string ClubLink, IReadOnlyList<MemberView> Accounts, IReadOnlyList<MemberView> NameOnly);

/// <summary>
/// A night's host call for one host: their nominations by number. ReplacedNominationId, on the answer to a nomination: the one
/// that had its number and was withdrawn for it; null when nothing was replaced (FR-019).
/// </summary>
public sealed record HostCallView(
    Guid GameNightId,
    DateOnly Date,
    PhaseView? HostCall,
    int MaxNominations,
    bool CanNominate,
    IReadOnlyList<MyNominationView> Mine,
    Guid? ReplacedNominationId = null);

/// <summary>One of the night's phases on the organiser's dashboard: its words, whether it is open, and when.</summary>
public sealed record DashboardPhaseView(string Name, string State, string? When, PhasePurpose? Purpose = null);

/// <summary>Organise: where the current night stands. TablesPublished is left out unless asked for.</summary>
public sealed record DashboardView(
    Guid GameNightId, string ClubName, DateOnly Date, TimeOnly StartTime, string Venue,
    IReadOnlyList<DashboardPhaseView> Phases, int Registered, int? Capacity, int Offered, int Picked,
    string WhatsAppReminder, int Hosts = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? TablesPublished = null);

/// <summary>
/// The club link as the full attendee system (docs/archive/design.md, Club link): every upcoming game night and
/// the viewer's own name when the page names them (no list of every name: FR-314-2; names come from suggest_names).
/// Total, Page and PageSize are set only when the nights list was asked for a page, a search or a filter (FR-101-6).
/// </summary>
public sealed record AttendeeNightsView(
    string ClubName,
    IReadOnlyList<AttendeeNightView> Nights,
    Guid? SignedInAs,
    PersonView? You = null,
    int? Total = null,
    int? Page = null,
    int? PageSize = null);

/// <summary>The viewer's own name on the club link: only the signed-in person's, or the one this browser remembers; empty for anyone else.</summary>
public sealed record MyNameView(PersonView? Person);

/// <summary>
/// One upcoming game night on a list of them; RegisteredIds says who is coming (names show on its page). The club link's
/// list gives WaitingList. The signed-in member's gives HostIds and TablesPublished, which says its tables can be seen.
/// What a list doesn't give is left out.
/// </summary>
public sealed record AttendeeNightView(
    Guid GameNightId,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int? Capacity,
    int Registered,
    IReadOnlyList<PhaseView> Phases,
    IReadOnlyList<Guid> RegisteredIds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? TablesPublished = null,
    string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<Guid>? HostIds = null,
    bool Cancelled = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<Guid>? WaitingList = null)
{
    /// <summary>Full only when a limit (Capacity) is set and reached (#113): then "+ Join the reserves".</summary>
    public bool Full => NightPlaceRules.IsFull(Capacity, Registered);

    /// <summary>
    /// Places are kept for the waiting list (FR-008): the night is full, or anyone is on the list (after voting closes a
    /// freed place is kept for them). Then "+ Join the reserves" replaces "I'm coming". Left out when the night has room and
    /// the list doesn't give who is waiting.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? MustWaitForPlace => Full || WaitingList is not null ? NightPlaceRules.MustWaitForPlace(Capacity, Registered, WaitingList?.Count ?? 0) : null;

    /// <summary>The phase open now (the later one when two are, as the Night page says), else the next to open, else the last (board 17: one phase per night).</summary>
    public PhaseView? CurrentPhase =>
        Phases.LastOrDefault(p => p.State == "Open") ?? Phases.FirstOrDefault(p => p.State == "Pending") ?? (Phases.Count > 0 ? Phases[^1] : null);

    /// <summary>Not open yet: its Host call has not started (FR-055d).</summary>
    public bool NotOpenYet => !Phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State != "Pending");

    public bool VotingOpen => Phases.Any(p => p.Purpose == PhasePurpose.Voting && p.State == "Open");
    public bool HostCallOpen => Phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State == "Open");

    /// <summary>When the Host call opens, while it has not yet.</summary>
    public DateTimeOffset? OpensAt => Phases.FirstOrDefault(p => p.Purpose == PhasePurpose.HostCall && p.State == "Pending")?.OpensAt;

    /// <summary>
    /// Active (T230, decided 2026-12-10): from when the night's Host call opens until the night has happened
    /// (its date and closing time, in the club's local time, have passed). A cancelled night is not.
    /// </summary>
    public bool IsActive(DateTime localNow) =>
        !Cancelled && Phases.Any(p => p.Purpose == PhasePurpose.HostCall && p.State != "Pending") && Date.ToDateTime(ClosingTime) > localNow;
}

/// <summary>Current night first (T230): the one active night to open directly, or none (show the list).</summary>
public static class ActiveNights
{
    public static AttendeeNightView? OnlyOne(IEnumerable<AttendeeNightView> nights, DateTime localNow)
    {
        var active = nights.Where(n => n.IsActive(localNow)).Take(2).ToList();
        return active.Count == 1 ? active[0] : null;
    }
}
