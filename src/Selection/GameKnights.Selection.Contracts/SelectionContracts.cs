using System.Text.Json.Serialization;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Contracts;

public enum PhaseStateDto
{
    Pending,
    Open,
    Closed,
}

/// <summary>A phase, named by the id its selection mode gives it (ISelectionMode.Phases); an empty OpensAt waits for the phase before it, an empty ClosesAt closes when the organiser closes it.</summary>
public sealed record PhaseDto(string Kind, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, PhaseStateDto State, bool Locked, PhasePurpose? Purpose = null);

/// <summary>An expansion a host brings: from BGG (with its id) or free text.</summary>
public sealed record ExpansionDto(int? BggId, string Name, int? MaxPlayers);

/// <summary>How a nomination's game is learned (FR-012b): a suggestion only; nothing is refused or blocked because of it.</summary>
public enum TeachingChoice
{
    /// <summary>"Watch a video": the default.</summary>
    WatchVideo,

    /// <summary>"Willing to teach": the host teaches at the table.</summary>
    WillingToTeach,

    /// <summary>"Must watch a video": players learn before they come.</summary>
    MustWatchVideo,
}

/// <summary>Plain words for a teaching choice.</summary>
public static class TeachingChoices
{
    public static string Words(this TeachingChoice choice) => choice switch
    {
        TeachingChoice.WillingToTeach => "Willing to teach",
        TeachingChoice.MustWatchVideo => "Must watch a video",
        _ => "Watch a video",
    };
}

/// <summary>
/// A host's nomination. <c>Number</c> is which of the host's games it is (#113, FR-019). <c>ReplacedNominationId</c>, only on
/// the answer to a nomination: the one that had its number and was withdrawn for it; null when nothing was replaced.
/// </summary>
public sealed record OfferedHostDto(
    Guid NominationId, PersonId Host, bool Preferred, int MinPlayers, int MaxPlayers, IReadOnlyList<ExpansionDto> Expansions,
    TeachingChoice Teaching = TeachingChoice.WatchVideo, string? TutorialLink = null, bool? TableTeach = null, int Number = 0, Guid? ReplacedNominationId = null);

/// <summary>An offered game with its hosts; how many ranked it is <see cref="ISelectionQueries.GetRankedCountsAsync"/>.</summary>
public sealed record OfferedGameDto(GameId GameId, IReadOnlyList<OfferedHostDto> Hosts);

/// <summary>A voter's answer for a game on their ballot (FR-016d); a game with no answer is unanswered.</summary>
public enum TeachAnswer
{
    /// <summary>"Needs a teach".</summary>
    NeedsTeach,

    /// <summary>"Knows the game".</summary>
    KnowsGame,
}

/// <summary>
/// A ballot. <c>Teach</c> holds the voter's teach answers, only for games ranked or ticked OK (FR-016d);
/// <c>IsDefault</c> marks a host's default of their own nominations, not yet changed (FR-016a). <c>Ranks</c> leaves empty
/// places out; <c>Places</c> holds each choice in its own place, which is the place it counts as (FR-018).
/// <c>AnyGame</c>: the voter will play any game, in place of picks (FR-021), and
/// <c>PreferredComplexity</c> how heavy they would like it, null for no preference (FR-027).
/// </summary>
public sealed record BallotDto(
    PersonId PersonId, IReadOnlyList<GameId> Ranks, IReadOnlyList<GameId> Ok, IReadOnlyList<GameId> No, Channel Channel, bool IsProxy, DateTimeOffset UpdatedAt,
    IReadOnlyDictionary<GameId, TeachAnswer>? Teach = null, bool IsDefault = false, IReadOnlyList<GameId>? Places = null, bool AnyGame = false,
    PreferredComplexity? PreferredComplexity = null)
{
    /// <summary>Whether the voter has chosen: picks, or any game. What "have picked" counts.</summary>
    public bool HasChosen => Ranks.Count > 0 || AnyGame;
}

public interface ISelectionQueries
{
    Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct);
    /// <summary>The phases of each of these nights, with one query for each kind of data; every night asked for is in the answer.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PhaseDto>>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct);
    /// <summary>The offered games of each of these nights, with one query for each kind of data; every night asked for is in the answer.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<OfferedGameDto>>> GetOfferedGamesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>How many people ranked each game the night offers, 0 included (counts, never names).</summary>
    Task<IReadOnlyList<RankedCount>> GetRankedCountsAsync(GameNightId night, CancellationToken ct);
    /// <summary>Who hosts on the night: everyone with a game offered.</summary>
    Task<IReadOnlyList<PersonId>> GetHostsAsync(GameNightId night, CancellationToken ct);
    /// <summary>The hosts of each of these nights, in one query; every night asked for is in the answer.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PersonId>>> GetHostsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>Who has chosen for the night: picks, a host's own games counting as theirs, or any game. "Have picked" counts them.</summary>
    Task<IReadOnlyList<PersonId>> GetPeopleWhoHaveChosenAsync(GameNightId night, CancellationToken ct);
    Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct);
    /// <summary>Every ballot. Organisers and Seating only: votes are private to the voter and organisers.</summary>
    Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct);
    /// <summary>The ballots of each of these nights, with one query for each kind of data; every night asked for is in the answer.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<BallotDto>>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);

    /// <summary>
    /// The night's settings snapshot, taken when it opened (FR-040, FR-021a; T101): how many games each person
    /// ranks; for a night opened before #117 also the points per rank and for OK it opened with (Seating holds them for
    /// every later night). Read this for a night, never the club's current settings.
    /// Its mode is always the one the night runs (<see cref="SelectionModeOf"/>), whatever name is stored.
    /// </summary>
    Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct);

    /// <summary>
    /// Which of these nights have all four of their own points per rank stored here (1st, 2nd, 3rd and OK): only nights
    /// opened before #117. A night with some or none of them is left out. One read for all of them, and it stores
    /// nothing, so Seating asks it before it fixes the open nights' points.
    /// </summary>
    Task<IReadOnlySet<GameNightId>> GetNightsWithCompleteOwnPointsPerRankAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);

    /// <summary>
    /// The member's remembered OK and Not for me marks (FR-101-12) for games the night offers that have no mark or rank on
    /// their ballot for it. For that member alone: never shown to others.
    /// </summary>
    Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct);

    /// <summary>The club's default selection mode, Selection's own (#117): the mode a new night's snapshot takes; empty when no Selection is there to say.</summary>
    Task<string> GetClubSelectionModeAsync(CancellationToken ct) => Task.FromResult("");

    /// <summary>
    /// The selection mode a night with these settings runs: the one they name, else the first mode the app registers.
    /// Reads nothing. Screens ask it how the night behaves, such as how My picks fills places.
    /// </summary>
    ISelectionMode SelectionModeOf(SelectionClubSettings nightSettings) => throw new NotSupportedException();

    /// <summary>The night's phases as its selection mode declares them, in order, each with the stage that runs it.</summary>
    Task<IReadOnlyList<ModePhase>> GetPhaseListAsync(GameNightId night, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ModePhase>>([]);

    /// <summary>
    /// The member messages the night's stage strategies declare, each with the id of the phase it belongs to; for no
    /// night, those of the club's current selection mode (the My messages list).
    /// </summary>
    Task<IReadOnlyList<(string Phase, PhaseMessage Message)>> GetPhaseMessagesAsync(GameNightId? night, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<(string Phase, PhaseMessage Message)>>([]);
}

/// <summary>Remembered marks carried to a night (FR-101-12): games the member last marked OK, and Not for me.</summary>
public sealed record RememberedMarksDto(IReadOnlyList<GameId> Ok, IReadOnlyList<GameId> No);

public interface IRankOfferedGames
{
    Task<Result<BallotDto>> CastAsync(
        GameNightId nightId, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlyList<GameId> no,
        PersonId? actor, Channel channel, CancellationToken ct, IReadOnlyDictionary<GameId, TeachAnswer>? teach = null, bool? anyGame = null,
        PreferredComplexity? preferredComplexity = null);

    /// <summary>
    /// Why this person can't change their ballot for the night at all now (voting not open or closed, or they aren't coming);
    /// null when they can. <see cref="CastAsync"/> asks it first.
    /// </summary>
    Task<Refusal?> MayCastAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct);
}

/// <summary>
/// An offer to bring a game. <c>Number</c> (FR-019): which of the host's games it is; one in use replaces the game there, and
/// left out it is the lowest free one, replacing nothing.
/// </summary>
public sealed record NominateRequest(GameNightId NightId, GameId GameId, bool Preferred, int? MinPlayers, int? MaxPlayers, int? Number = null);

/// <summary>
/// The host call (#54): every method names who acts and how they reached the app, so each change is audited with
/// both. The actor may act when they are an organiser, when they are the host, or through the club link for a
/// name-only host; the seeds act as <see cref="Channel.System"/> with no actor.
/// </summary>
public interface INominate
{
    Task<Result<OfferedHostDto>> NominateAsync(NominateRequest request, PersonId host, PersonId? actor, Channel channel, CancellationToken ct);
    /// <summary>
    /// Why this person can't nominate a game for the night at all now (not theirs to nominate, nominations closed, or
    /// <c>night-full</c>, <c>already-waiting</c> or <c>people-waiting</c> for someone who isn't coming, FR-008), or not with this
    /// <paramref name="number"/> (<c>nomination-number-invalid</c>, FR-019); null when they can. Asked before the game is looked
    /// up or added, so a refused nomination saves nothing. With <paramref name="newGame"/>, the players of a game the club's games don't
    /// have yet, everything else that would refuse it is asked too (<c>voting-closed</c> for a number in use, <c>nomination-limit</c>
    /// and <c>players-out-of-range</c> for the <paramref name="min"/> and <paramref name="max"/> asked for): such a game is saved to be offered.
    /// </summary>
    Task<Refusal?> MayNominateAsync(
        GameNightId nightId, PersonId host, PersonId? actor, Channel channel, int? number, CancellationToken ct,
        PlayerRange? newGame = null, int? min = null, int? max = null);

    /// <summary>The same, asked before <see cref="NominateForAsync"/>: <c>organisers-only</c> for anyone else.</summary>
    Task<Refusal?> MayNominateForAsync(
        GameNightId nightId, PersonId host, PersonId organiser, int? number, CancellationToken ct,
        PlayerRange? newGame = null, int? min = null, int? max = null);

    /// <summary>An organiser nominates for a chosen member (proxy, audited), at any time (M21; NM-17).</summary>
    Task<Result<OfferedHostDto>> NominateForAsync(NominateRequest request, PersonId host, PersonId organiser, Channel channel, CancellationToken ct);
    Task<Result<bool>> WithdrawAsync(GameNightId nightId, Guid nominationId, PersonId? actor, Channel channel, CancellationToken ct);
    Task<Result<bool>> MarkPreferredAsync(GameNightId nightId, Guid nominationId, PersonId host, PersonId? actor, Channel channel, CancellationToken ct);
    /// <summary>Set the player range (FR-037): the host or an organiser.</summary>
    Task<Result<OfferedHostDto>> SetPlayersAsync(GameNightId nightId, Guid nominationId, int minPlayers, int maxPlayers, PersonId? actor, Channel channel, CancellationToken ct);
    Task<Result<OfferedHostDto>> AddExpansionAsync(GameNightId nightId, Guid nominationId, ExpansionDto expansion, PersonId? actor, Channel channel, CancellationToken ct);
    Task<Result<OfferedHostDto>> RemoveExpansionAsync(GameNightId nightId, Guid nominationId, string name, PersonId? actor, Channel channel, CancellationToken ct);
    /// <summary>The host's table-teach switch for their own table (FR-046a, T221); null follows the club's policy.</summary>
    Task<Result<OfferedHostDto>> SetTableTeachAsync(GameNightId nightId, Guid nominationId, bool? on, PersonId? actor, Channel channel, CancellationToken ct);
    /// <summary>How the game is learned (FR-012b): the host or an organiser; never refused for its value.</summary>
    Task<Result<OfferedHostDto>> SetTeachingAsync(GameNightId nightId, Guid nominationId, TeachingChoice teaching, PersonId? actor, Channel channel, CancellationToken ct);
    /// <summary>The host's tutorial link for the game (FR-012a), or null to clear it: the host or an organiser.</summary>
    Task<Result<OfferedHostDto>> SetTutorialLinkAsync(GameNightId nightId, Guid nominationId, string? tutorialLink, PersonId? actor, Channel channel, CancellationToken ct);
}

public interface IControlPhases
{
    Task<Result<PhaseDto>> CloseAsync(GameNightId nightId, string kind, PersonId organiser, CancellationToken ct);
    /// <summary>A new close time, or (null) until the organiser closes it.</summary>
    Task<Result<PhaseDto>> ExtendAsync(GameNightId nightId, string kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct);
    /// <summary>Reopen until a time, or (null) until the organiser closes it again.</summary>
    Task<Result<PhaseDto>> ReopenAsync(GameNightId nightId, string kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct);
    /// <summary>Open a phase that has not opened yet, now.</summary>
    Task<Result<PhaseDto>> OpenAsync(GameNightId nightId, string kind, PersonId organiser, CancellationToken ct);
}

/// <summary>
/// Seating tells Selection that a night's tables are published: from then on its phases can't be closed,
/// opened, extended or reopened (FR-010). Not an organiser action, so no API operation of its own.
/// </summary>
public interface ILockPhases
{
    Task LockAsync(GameNightId nightId, CancellationToken ct);

    /// <summary>
    /// Tables are published: any phase still open, or not yet opened, closes now, quietly (the tables published
    /// message is the one people get), and the phases lock. Each close is audited for the actor. Safe to run again.
    /// </summary>
    Task CloseForPublishedTablesAsync(GameNightId nightId, PersonId? actor, CancellationToken ct);
}

public interface IAdvanceDuePhases
{
    /// <summary>Open and close whatever is due. Safe to run twice.</summary>
    Task<int> AdvanceAsync(CancellationToken ct);
}

public sealed record PhaseOpened(GameNightId GameNightId, [property: JsonConverter(typeof(PhaseIdJsonConverter))] string Kind, DateTimeOffset? ClosesAt) : DomainEvent;

/// <summary>
/// A phase closes soon. <paramref name="Reminder"/> is which of its reminders this is (1 is the first, the furthest from
/// the close; up to 3) and <paramref name="MinutesBefore"/> how long before the close that reminder was set for.
/// </summary>
public sealed record PhaseClosingSoon(GameNightId GameNightId, [property: JsonConverter(typeof(PhaseIdJsonConverter))] string Kind, DateTimeOffset ClosesAt, int Reminder = 1, int? MinutesBefore = null) : DomainEvent;

public sealed record PhaseClosed(GameNightId GameNightId, [property: JsonConverter(typeof(PhaseIdJsonConverter))] string Kind) : DomainEvent;

public sealed record PhaseChanged(GameNightId GameNightId, [property: JsonConverter(typeof(PhaseIdJsonConverter))] string Kind, string Change, DateTimeOffset? ClosesAt, PersonId? Actor)
    : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => $"Phase{Change}";
    public string Subject => $"{GameNightId}/{Kind}";
    public string? Before => null;
    public string? After => ClosesAt?.ToString("O") ?? "closes by hand";
}

public sealed record GamesOffered(GameNightId GameNightId, GameId GameId, PersonId Host) : DomainEvent;

/// <summary>
/// A host nominated a game, raised in the same save as <see cref="GamesOffered"/> (#120). GameNights handles it and
/// signs the host up for the night, so Selection never writes GameNights' data. <paramref name="ByOrganiser"/>: an organiser
/// offered it, so the sign-up is not held to the night's limit (#113, FR-008).
/// </summary>
public sealed record HostNominated(GameNightId GameNightId, PersonId Host, bool ByOrganiser = false) : DomainEvent;

/// <summary>
/// One of a night's phases opened or reopened (#113, FR-008): an organiser opened or reopened it, gave it more time after it
/// closed, or closed the phase before it, or its scheduled time came. GameNights handles it and gives the free places to the
/// first people waiting, so Selection never writes GameNights' data.
/// </summary>
public sealed record PhaseOpenedOrReopened(GameNightId GameNightId) : DomainEvent;

/// <summary>An organiser nominated a game for a member (proxy); GamesOffered is raised as well.</summary>
public sealed record NominatedForMember(GameNightId GameNightId, GameId GameId, PersonId Host, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.Proxy;
    public string Action => nameof(NominatedForMember);
    public string Subject => $"{GameNightId}/{GameId}";
    public string? Before => null;
    public string? After => Host.ToString();
}

/// <summary>A host nominated a game themselves, or the club link or the import did it for them (#54); proxy nominations raise <see cref="NominatedForMember"/> instead.</summary>
public sealed record Nominated(GameNightId GameNightId, GameId GameId, PersonId Host, PersonId? Actor, Channel Channel) : DomainEvent, IAuditableEvent
{
    public string Action => nameof(Nominated);
    public string Subject => $"{GameNightId}/{GameId}";
    public string? Before => null;
    public string? After => Host.ToString();
}

/// <summary>The host marked one of their nominations as the one they would most like to run (#54).</summary>
public sealed record NominationPreferred(GameNightId GameNightId, GameId GameId, PersonId Host, PersonId? Actor, Channel Channel) : DomainEvent, IAuditableEvent
{
    public string Action => nameof(NominationPreferred);
    public string Subject => $"{GameNightId}/{GameId}";
    public string? Before => null;
    public string? After => Host.ToString();
}

/// <summary>A nomination was withdrawn. Stored payloads from before #54 carry the channel they were labelled with (SignedIn).</summary>
public sealed record NominationWithdrawn(GameNightId GameNightId, GameId GameId, PersonId Host, PersonId? Actor, Channel Channel) : DomainEvent, IAuditableEvent
{
    public string Action => nameof(NominationWithdrawn);
    public string Subject => $"{GameNightId}/{GameId}";
    public string? Before => Host.ToString();
    public string? After => null;
}

/// <summary>A nomination's details changed; an organiser changing another host's is a proxy change (NM-22).</summary>
public sealed record NominationChanged(GameNightId GameNightId, GameId GameId, PersonId Host, PersonId? Actor, Channel Channel, string Change)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(NominationChanged);
    public string Subject => $"{GameNightId}/{GameId}";
    public string? Before => null;
    public string? After => Change;
}

public sealed record VotesChanged(GameNightId GameNightId, PersonId PersonId, PersonId? Actor, Channel Channel, string Ballot)
    : DomainEvent, IAuditableEvent
{
    public string Action => nameof(VotesChanged);
    public string Subject => $"{GameNightId}/{PersonId}";
    public string? Before => null;
    public string? After => Ballot;
}

/// <summary>Set the club's default selection mode (#117); organisers only. The mode is a name the club offers.</summary>
public interface ISetClubSelectionDefaults
{
    Task<Result<string>> SetAsync(string mode, PersonId organiser, CancellationToken ct);
}
