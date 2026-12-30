using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Seating.Contracts;

public sealed record TableDto(int TableNo, GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, IReadOnlyList<PersonId> Seats);

/// <summary>The organiser's view: draft tables, what members see, and what publishing would warn about.</summary>
public sealed record SeatingDto(
    GameNightId GameNightId,
    IReadOnlyList<TableDto> Draft,
    IReadOnlyList<TableDto>? Published,
    DateTimeOffset? PublishedAt,
    bool HasUnpublishedChanges,
    IReadOnlyList<PersonId> Unseated,
    IReadOnlyList<int> TablesBelowMinimum,
    IReadOnlyList<string>? Warnings = null,
    IReadOnlyList<ProposalDto>? Proposals = null,
    int? GamesToRun = null,
    PointsPerRank? NightPoints = null,
    IReadOnlyList<SeatRulesDto>? SeatRules = null,
    IReadOnlyList<PersonId>? Newcomers = null,
    Guid? AdoptedProposal = null,
    string? AdoptedStrategy = null,
    int HandChanges = 0,
    IReadOnlyList<GameId>? NoWeight = null);

/// <summary>What the night's placement rules say about one seated person at their table (FR-045).</summary>
public sealed record SeatRulesDto(int TableNo, PersonId PersonId, IReadOnlyList<PlacementResult> Results);

/// <summary>A strategy's draft kept to compare (T134): its tables, who it leaves unseated and any warnings.</summary>
public sealed record ProposalDto(
    Guid Id, string Strategy, int? GamesToRun, int Seed, DateTimeOffset At, IReadOnlyList<TableDto> Tables, IReadOnlyList<PersonId> Unseated, IReadOnlyList<string> Warnings);

/// <summary>What publishing did and warned about (FR-025): <see cref="Breaks"/> are the published seats that break a hard placement rule.</summary>
public sealed record PublishResultDto(
    bool First, IReadOnlyList<PersonId> Changed, IReadOnlyList<PersonId> Unseated, IReadOnlyList<int> TablesBelowMinimum, IReadOnlyList<SeatRulesDto>? Breaks = null);

public interface ISeatingQueries
{
    /// <summary>The published tables, or null before the first Publish. Drafts are never exposed here.</summary>
    Task<IReadOnlyList<TableDto>?> GetPublishedAsync(GameNightId night, CancellationToken ct);

    /// <summary>The published tables of each of these nights, in one query; a night not published yet is left out.</summary>
    Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<TableDto>>> GetPublishedAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);

    /// <summary>How many tables the night has published; null until they are.</summary>
    Task<int?> CountPublishedTablesAsync(GameNightId night, CancellationToken ct);

    /// <summary>The published table this person hosts or sits at on the night; null when they are at none, or none are published.</summary>
    Task<TableDto?> GetTableOfAsync(GameNightId night, PersonId person, CancellationToken ct);

    /// <summary>Which of these nights have published tables, in one query that reads no table.</summary>
    Task<IReadOnlySet<GameNightId>> GetNightsWithPublishedTablesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);

    /// <summary>The points per rank the organiser set for this night on Build tables (FR-021a), or null to use the night's snapshot.</summary>
    Task<PointsPerRank?> GetNightPointsAsync(GameNightId night, CancellationToken ct);

    /// <summary>The club's table building defaults, Seating's own (#117): the strategy a new night opens with, the points per rank and the newcomer nights.</summary>
    Task<ClubTableBuildingDefaults> GetClubTableBuildingDefaultsAsync(CancellationToken ct) => Task.FromResult(ClubTableBuildingDefaults.Unset);

    /// <summary>
    /// The night's table building strategy, fixed when it opened (#117, FR-006): the night's chosen one, else the club's
    /// default then; a night opened before Seating fixed it reads GameNights' stored one. By hand for a night not known.
    /// </summary>
    Task<string> GetNightTableBuildingAsync(GameNightId night, CancellationToken ct) => Task.FromResult(ClubTableBuildingDefaults.ByHand);

    /// <summary>
    /// The points per rank the night opened with (#117, FR-003): fixed by Seating when it opened, else (a night opened
    /// before) those Selection stored then. Not the organiser's own points for the night: see <see cref="GetNightPointsAsync"/>.
    /// </summary>
    Task<PointsPerRank> GetNightOpeningPointsAsync(GameNightId night, CancellationToken ct) => Task.FromResult(new PointsPerRank());
}

/// <summary>
/// The club's table building defaults (#117), stored by Seating: the strategy Build tables opens a new night with,
/// the points per rank and for OK, and how many of a person's first game nights count them as new (FR-022b).
/// A club that has set none has By hand, 3/2/1/0.5 and 3.
/// </summary>
public sealed record ClubTableBuildingDefaults(string TableBuilding, PointsPerRank Points, int NewcomerNights)
{
    public const string ByHand = "ByHand";

    /// <summary>A club that has set none: By hand, 3/2/1/0.5, 3 newcomer nights.</summary>
    public static ClubTableBuildingDefaults Unset { get; } = new(ByHand, new PointsPerRank(), 3);
}

/// <summary>Set the club's table building defaults (#117); organisers only. Refuses negative points and newcomer nights outside 0 to 52.</summary>
public interface ISetClubTableBuildingDefaults
{
    Task<Result<ClubTableBuildingDefaults>> SetAsync(ClubTableBuildingDefaults defaults, PersonId organiser, CancellationToken ct);
}

/// <summary>The organiser's seating use cases. Every change is to the draft until Publish (FR-024).</summary>
public interface IArrangeSeating
{
    /// <summary>The draft, with one table per game that runs.</summary>
    Task<Result<SeatingDto>> GetDraftAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>Seat or move a person to a table.</summary>
    Task<Result<SeatingDto>> SeatAsync(GameNightId night, PersonId person, int tableNo, PersonId organiser, CancellationToken ct);
    Task<Result<SeatingDto>> UnseatAsync(GameNightId night, PersonId person, PersonId organiser, CancellationToken ct);
    /// <summary>Change a table's host and player limits (FR-027); with no host given, its host stays.</summary>
    Task<Result<SeatingDto>> OverrideTableAsync(GameNightId night, int tableNo, PersonId? host, int minPlayers, int maxPlayers, PersonId organiser, CancellationToken ct);
    /// <summary>Show members the draft. Warns about unseated people and short tables; never blocks.</summary>
    Task<Result<PublishResultDto>> PublishAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>Each offered game's points and voters by place, under every strategy (FR-022), and the strategies offered.</summary>
    Task<Result<VotersByGameDto>> GetVotersAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>The table analyses (Demand vs seats, Forecast tables) of the draft and of each kept proposal (FR-041, T109).</summary>
    Task<Result<TableAnalysesDto>> GetAnalysesAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>The organiser decides which offers run (FR-021): one table each; a set table limit caps the number of games.</summary>
    Task<Result<SeatingDto>> SetGamesThatRunAsync(GameNightId night, IReadOnlyList<Guid> offerIds, PersonId organiser, CancellationToken ct);
    /// <summary>Run a table building strategy and take its proposal as the draft (FR-019a); <paramref name="gamesToRun"/> is the organiser's number of games, or null for the strategy to propose one (FR-021).</summary>
    Task<Result<SeatingDto>> BuildAsync(GameNightId night, string strategy, int? gamesToRun, PersonId organiser, CancellationToken ct);
    /// <summary>Run a strategy and keep its draft as a proposal to compare, without changing the draft (FR-019a, T134).</summary>
    Task<Result<SeatingDto>> ProposeAsync(GameNightId night, string strategy, int? gamesToRun, PersonId organiser, CancellationToken ct);
    /// <summary>Make a kept proposal the draft (T134).</summary>
    Task<Result<SeatingDto>> AdoptAsync(GameNightId night, Guid proposalId, PersonId organiser, CancellationToken ct);
    /// <summary>Store the organiser's number of games to run; null clears it so a strategy proposes one (FR-021, T145).</summary>
    Task<Result<SeatingDto>> SetGamesToRunAsync(GameNightId night, int? count, PersonId organiser, CancellationToken ct);
    /// <summary>This night's points per rank; null returns to the club's (FR-021a, T146).</summary>
    Task<Result<SeatingDto>> SetPointsAsync(GameNightId night, PointsPerRank? points, PersonId organiser, CancellationToken ct);
    /// <summary>By hand: add a table for an offered game and its host.</summary>
    Task<Result<SeatingDto>> AddTableAsync(GameNightId night, Guid offerId, PersonId organiser, CancellationToken ct);
    /// <summary>By hand: drop a table; its people go back to not seated.</summary>
    Task<Result<SeatingDto>> RemoveTableAsync(GameNightId night, int tableNo, PersonId organiser, CancellationToken ct);
    /// <summary>By hand: change a table's game to another offer; its players stay.</summary>
    Task<Result<SeatingDto>> SwapGameAsync(GameNightId night, int tableNo, Guid offerId, PersonId organiser, CancellationToken ct);
    /// <summary>By hand: seat everyone not seated yet whose 1st choice is the table's game, in sign-up order, until the table is full.</summary>
    Task<Result<SeatingDto>> SeatFirstChoicesAsync(GameNightId night, int tableNo, PersonId organiser, CancellationToken ct);
    /// <summary>History: the night's builds of the draft, newest first (T280, M138). Every build is kept (NM-42 undecided).</summary>
    Task<Result<IReadOnlyList<TablesBuildDto>>> GetBuildsAsync(GameNightId night, PersonId organiser, CancellationToken ct);
    /// <summary>Make an earlier build the draft; a new History entry records it. After publishing it only leaves changes to publish.</summary>
    Task<Result<SeatingDto>> RestoreBuildAsync(GameNightId night, Guid buildId, PersonId organiser, CancellationToken ct);
}

/// <summary>One History entry on Build tables (data-model.md TablesBuild): when, by whom, how, and how many are seated, tables and problems. Not its draft.</summary>
public sealed record TablesBuildDto(
    Guid Id, DateTimeOffset At, PersonId By, string Method, int SeatedCount, int ProblemCount, int Tables, Guid? RestoredFrom);

/// <summary>An organiser restored an earlier build of the draft from History (T280).</summary>
public sealed record TablesBuildRestored(GameNightId GameNightId, Guid BuildId, Guid RestoredFrom, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TablesBuildRestored);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => $"restored build {RestoredFrom} as {BuildId}";
}

/// <summary>The organiser adopted a kept proposal as the draft.</summary>
/// <remarks><see cref="TonightsMethod"/> is false when the organiser used a method other than the night's own (T254); the club log says so.</remarks>
public sealed record ProposalAdopted(GameNightId GameNightId, string Strategy, Guid ProposalId, PersonId? Actor, bool TonightsMethod = true) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(ProposalAdopted);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => $"{Strategy} draft {ProposalId}" + (TonightsMethod ? "" : ", not tonight's method");
}

/// <summary>The organiser changed the night's table building settings: games to run or points per rank.</summary>
public sealed record TableSettingsChanged(GameNightId GameNightId, string Setting, string? Value, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TableSettingsChanged);
    public string Subject => $"{GameNightId}/{Setting}";
    public string? Before => null;
    public string? After => Value ?? "club default";
}

/// <summary>The organiser added, dropped or changed the game of a draft table.</summary>
public sealed record DraftTableChanged(GameNightId GameNightId, int TableNo, string Change, GameId? GameId, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(DraftTableChanged);
    public string Subject => $"{GameNightId}/table {TableNo}";
    public string? Before => null;
    public string? After => GameId is { } g ? $"{Change} {g}" : Change;
}

/// <summary>A table building strategy the club offers.</summary>
/// <summary>A table building strategy: its plain name and sentence for the method picker, and why tonight's ballots don't allow it (null when they do; T254).</summary>
public sealed record StrategyDto(string Name, string DisplayName, string HowItWorks, string? PlainName = null, string? Plainly = null, string? Disallowed = null);

/// <summary>One host's offer with its game's points and voters by place (1st, 2nd, 3rd, OK).</summary>
public sealed record OfferPointsDto(
    Guid OfferId, GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, bool Preferred, decimal Points, bool Runs,
    IReadOnlyList<PersonId> First, IReadOnlyList<PersonId> Second, IReadOnlyList<PersonId> Third, IReadOnlyList<PersonId> Ok);

/// <summary>Points and voters by game, the strategies offered and the night's table limit (null when none is set).</summary>
public sealed record VotersByGameDto(
    PointsPerRank Points, int? TableLimit, IReadOnlyList<StrategyDto> Strategies, string DefaultStrategy,
    IReadOnlyList<OfferPointsDto> Offers, IReadOnlyList<VoterBallot> Ballots);

/// <summary>The organiser set the games that run.</summary>
public sealed record GamesThatRunSet(GameNightId GameNightId, IReadOnlyList<GameId> Games, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(GamesThatRunSet);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => string.Join(",", Games);
}

/// <summary>A table building strategy drafted the tables.</summary>
public sealed record TablesBuilt(GameNightId GameNightId, string Strategy, int? GamesToRun, int Seed, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TablesBuilt);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => $"{Strategy}, games {GamesToRun?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "proposed"}, seed {Seed}";
}

/// <summary>Tables went public. <see cref="Changed"/> is who to tell: everyone seated the first time, else only those whose seat changed.</summary>
public sealed record TablesPublished(GameNightId GameNightId, bool First, IReadOnlyList<PersonId> Changed, PersonId? Actor)
    : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TablesPublished);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => string.Join(",", Changed);
}

/// <summary>
/// An organiser seated, moved or unseated someone in the draft (null table = unseated). <see cref="OverriddenRules"/>
/// names the hard placement rules the seat breaks, which the organiser overrode (FR-045a).
/// </summary>
public sealed record SeatChanged(GameNightId GameNightId, PersonId PersonId, int? TableNo, PersonId? Actor, string? OverriddenRules = null) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(SeatChanged);
    public string Subject => $"{GameNightId}/{PersonId}";
    public string? Before => null;
    public string? After => (TableNo?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unseated")
        + (OverriddenRules is null ? "" : $" (overrides {OverriddenRules})");
}

/// <summary>An organiser changed a table's host or player limits.</summary>
public sealed record TableOverridden(GameNightId GameNightId, int TableNo, PersonId Host, int MinPlayers, int MaxPlayers, PersonId? Actor)
    : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(TableOverridden);
    public string Subject => $"{GameNightId}/table {TableNo}";
    public string? Before => null;
    public string? After => $"host {Host}, {MinPlayers}-{MaxPlayers} players";
}
