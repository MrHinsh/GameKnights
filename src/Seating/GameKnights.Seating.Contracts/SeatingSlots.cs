using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Contracts;

/// <summary>The club's settings as Seating's options read them: which option each slot uses.</summary>
public sealed record SeatingClubSettings(string Approach = "AllocatorWithReview", string Allocator = "Manual");

/// <summary>A game that runs, as an allocator lays out its table.</summary>
public sealed record TableGameDto(GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers);

/// <summary>What publishing would warn about; it never blocks (FR-025).</summary>
public sealed record SeatingReview(IReadOnlyList<PersonId> Unseated, IReadOnlyList<int> TablesBelowMinimum);

/// <summary>The outcome of publishing: who to tell (everyone seated the first time, else only changes).</summary>
public sealed record SeatingPublication(bool First, IReadOnlyList<PersonId> Changed, SeatingReview Warnings);

/// <summary>Slot: how a night's tables come about and reach the members.</summary>
public interface ISeatingApproach : IOption
{
    /// <summary>The allocator this approach drafts tables with.</summary>
    string AllocatorFor(SeatingClubSettings club);

    /// <summary>What the organiser reviews before publishing: unseated participants and short tables.</summary>
    SeatingReview Review(IReadOnlyList<TableDto> draft, IReadOnlyList<PersonId> participants);

    /// <summary>Publish the draft over what members saw before (null the first time).</summary>
    SeatingPublication Publish(IReadOnlyList<TableDto> draft, IReadOnlyList<TableDto>? published, IReadOnlyList<PersonId> participants);
}

/// <summary>Slot: how people are put at tables. Every change returns the whole new draft, or why not.</summary>
public interface IAllocator : IOption
{
    /// <summary>One table per game that runs, in order, keeping what it can of the current draft.</summary>
    IReadOnlyList<TableDto> LayOut(IReadOnlyList<TableGameDto> games, IReadOnlyList<TableDto> draft);

    /// <summary>Seat or move a person to a table.</summary>
    Result<IReadOnlyList<TableDto>> Seat(IReadOnlyList<TableDto> draft, PersonId person, int tableNo);

    Result<IReadOnlyList<TableDto>> Unseat(IReadOnlyList<TableDto> draft, PersonId person);

    /// <summary>Change a table's host and player limits (FR-027).</summary>
    Result<IReadOnlyList<TableDto>> OverrideTable(IReadOnlyList<TableDto> draft, int tableNo, PersonId host, int minPlayers, int maxPlayers);
}

/// <summary>
/// Points per place on a ballot, from the club's settings (3, 2, 1 and 0.5 for OK by default). Nothing
/// is scored at voting time: these points are worked out when tables are built, under every strategy.
/// </summary>
public sealed record PointsPerRank(decimal First = 3, decimal Second = 2, decimal Third = 1, decimal Ok = 0.5m)
{
    /// <summary>Points for a game at this place (0 is 1st); 4th and lower score 0.</summary>
    public decimal ForRank(int place) => place switch { 0 => First, 1 => Second, 2 => Third, _ => 0 };

    /// <summary>A game's points over every ballot.</summary>
    public decimal For(GameId game, IEnumerable<VoterBallot> ballots) =>
        ballots.Sum(b => (b.PlaceOf(game) is { } i ? ForRank(i) : 0) + (b.Ok.Contains(game) ? Ok : 0));
}

/// <summary>One host's offer of a game for the night, with the seats it has.</summary>
public sealed record HostOfferDto(Guid OfferId, GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, bool Preferred);

/// <summary>
/// A participant's ballot as table building reads it. <see cref="Teach"/> is the voter's teach answer per
/// listed game: true "Needs a teach", false "Knows the game" (FR-016d); it never changes points.
/// </summary>
public sealed record VoterBallot(PersonId Voter, IReadOnlyList<GameId> Ranks, IReadOnlyList<GameId> Ok, IReadOnlyDictionary<GameId, bool>? Teach = null)
{
    /// <summary>Whether the voter ranked the game or ticked it OK.</summary>
    public bool Supports(GameId game) => Ranks.Contains(game) || Ok.Contains(game);

    /// <summary>Where the voter ranked the game (0 is 1st), or null.</summary>
    public int? PlaceOf(GameId game)
    {
        for (var i = 0; i < Ranks.Count; i++)
        {
            if (Ranks[i] == game)
            {
                return i;
            }
        }

        return null;
    }
}

/// <summary>
/// What a table building strategy works from. <see cref="GamesToRun"/> is the organiser's number of
/// games (null: the strategy proposes one); <see cref="Seed"/> drives any draw, so the same input
/// and seed give the same tables (FR-020).
/// </summary>
public sealed record TableBuildingInput(
    IReadOnlyList<HostOfferDto> Offers,
    IReadOnlyList<VoterBallot> Ballots,
    IReadOnlyList<PersonId> Participants,
    IReadOnlyList<TableDto> Draft,
    int? TableLimit,
    PointsPerRank Points,
    int? GamesToRun = null,
    int Seed = 0,
    int? MaxRanks = null,
    IPlacementRules? Rules = null)
{
    /// <summary>The night's placement rules (FR-045): none when not given.</summary>
    public IPlacementRules PlacementRules => Rules ?? NoPlacementRules.Instance;

    /// <summary>The most games that may run: the organiser's number and the table limit, whichever is lower; null when neither is set.</summary>
    public int? MostGames => (GamesToRun is > 0 ? GamesToRun : null, TableLimit is > 0 ? TableLimit : null) switch
    {
        (int g, int t) => Math.Min(g, t),
        (int g, null) => g,
        (null, int t) => t,
        _ => null,
    };
}

/// <summary>A strategy's proposal: the tables, each with its game, host and seats. Anyone not seated is unseated.</summary>
public sealed record TableProposal(IReadOnlyList<TableDto> Tables, IReadOnlyList<string>? Warnings = null);

/// <summary>
/// Slot: how a night's tables are built from the offers and ballots (docs/design.md, Table building).
/// Every strategy gives a draft the organiser can change by hand before publishing. Deterministic.
/// </summary>
public interface ITableBuildingStrategy : IOption
{
    TableProposal Propose(TableBuildingInput input);
}

/// <summary>One line an analysis shows about a draft.</summary>
public sealed record TableAnalysisLine(string Label, string Value);

/// <summary>
/// Slot: an analysis shown beside a draft to compare proposals. No analysis is built yet
/// (Demand vs seats and Forecast tables are planned, tasks.md T109).
/// </summary>
public interface ITableAnalysis : IOption
{
    IReadOnlyList<TableAnalysisLine> Analyse(IReadOnlyList<TableDto> draft, IReadOnlyList<PersonId> participants);
}
