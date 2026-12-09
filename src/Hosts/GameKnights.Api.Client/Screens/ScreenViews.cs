using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Client.Screens;

// The views of screens composed across capabilities (GameKnights.Api's Screens). Each capability's own
// views are in its .Contracts project.

/// <summary>An offered game; Expansions and the host's player range come from the nomination(s) (FR-037).</summary>
public sealed record OfferedGameView(
    GameView Game, IReadOnlyList<string> HostNames, int RankedCount, bool FitsTheNight, IReadOnlyList<PickerView> PickedBy,
    IReadOnlyList<string>? Expansions = null, int? MinPlayers = null, int? MaxPlayers = null);

/// <summary>One person coming, with their picks in order (FR-018, FR-032).</summary>
public sealed record ParticipantView(Guid Id, string FirstName, bool HasAccount, IReadOnlyList<Guid> Picks, IReadOnlyList<Guid> Ok);

public sealed record OpenLinkView(
    Guid GameNightId,
    string ClubName,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int Capacity,
    int Registered,
    bool LinkClosed,
    IReadOnlyList<PhaseView> Phases,
    IReadOnlyList<OfferedGameView> OfferedGames,
    IReadOnlyList<PersonView> KnownNames,
    IReadOnlyList<PersonView> RegisteredPeople,
    int MaxRanks,
    IReadOnlyList<ParticipantView> Participants,
    Guid? SignedInAs)
{
    public bool VotingOpen => Phases.Any(p => p.Kind == "Voting" && p.State == "Open");
}

public sealed record SeatingView(
    Guid GameNightId,
    string ClubName,
    DateOnly Date,
    string ScoringMethod,
    IReadOnlyList<ScoreView> Scores,
    IReadOnlyList<SeatingTableView> Tables,
    IReadOnlyList<PersonView> Unseated,
    IReadOnlyList<int> TablesBelowMinimum,
    IReadOnlyList<PublicTableView> Preview,
    bool Published,
    bool HasUnpublishedChanges,
    DateTimeOffset? PublishedAt,
    string TablesLink);

/// <summary>
/// One of the host's nominations: players within BGG's range, up to AllowedMax when a chosen BGG expansion
/// supports more; Available is BGG's expansion list less those already added (FR-037).
/// </summary>
public sealed record MyNominationView(
    Guid NominationId, GameView Game, bool Preferred, int MinPlayers, int MaxPlayers, bool FitsTheNight,
    IReadOnlyList<string> Expansions, IReadOnlyList<ExpansionChoiceView> Available, int AllowedMax);

public sealed record MembersView(string InviteLink, OpenLinkControlView? OpenLink, IReadOnlyList<MemberView> Accounts, IReadOnlyList<MemberView> NameOnly);

public sealed record HostCallView(
    Guid GameNightId,
    DateOnly Date,
    PhaseView? HostCall,
    int MaxNominations,
    bool CanNominate,
    IReadOnlyList<MyNominationView> Mine);

public sealed record StageView(string Name, string State, string? When);

public sealed record DashboardView(
    Guid GameNightId, string ClubName, DateOnly Date, TimeOnly StartTime, string Venue,
    IReadOnlyList<StageView> Stages, bool TablesPublished, int Registered, int Capacity, int Offered, int Picked,
    string WhatsAppReminder);

/// <summary>
/// The club's link as the full attendee system (docs/design.md, Open link): every upcoming game night,
/// the names to pick from, and whether the link is the invite link. Usable is false once the link is
/// closed (changes then need signing in).
/// </summary>
public sealed record AttendeeNightsView(
    string ClubName,
    bool IsInvite,
    bool LinkClosed,
    IReadOnlyList<AttendeeNightView> Nights,
    IReadOnlyList<PersonView> KnownNames,
    Guid? SignedInAs);

/// <summary>One upcoming game night on the link's list; RegisteredIds says who is coming (names show on its page).</summary>
public sealed record AttendeeNightView(
    Guid GameNightId,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int Capacity,
    int Registered,
    IReadOnlyList<PhaseView> Phases,
    IReadOnlyList<Guid> RegisteredIds)
{
    public bool VotingOpen => Phases.Any(p => p.Kind == "Voting" && p.State == "Open");
    public bool HostCallOpen => Phases.Any(p => p.Kind == "HostCall" && p.State == "Open");
}