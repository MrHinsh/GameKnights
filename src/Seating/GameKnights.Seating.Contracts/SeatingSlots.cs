using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Contracts;

/// <summary>A game that runs, as its table is laid out.</summary>
public sealed record TableGameDto(GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers);

/// <summary>What publishing would warn about; it never blocks (FR-025).</summary>
public sealed record SeatingReview(IReadOnlyList<PersonId> Unseated, IReadOnlyList<int> TablesBelowMinimum);

/// <summary>The outcome of publishing: who to tell (everyone seated the first time, else only changes).</summary>
public sealed record SeatingPublication(bool First, IReadOnlyList<PersonId> Changed, SeatingReview Warnings);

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

/// <summary>One host's offer of a game for the night, with the seats it has and the game's weight (0: no weight, or weights not read).</summary>
public sealed record HostOfferDto(Guid OfferId, GameId GameId, PersonId Host, int MinPlayers, int MaxPlayers, bool Preferred, decimal Weight = 0);

/// <summary>
/// A participant's ballot as table building reads it. <see cref="Ranks"/> holds each choice in its own place, an empty id where
/// a place is empty: a choice counts as the place it holds, so a lone 3rd is a 3rd (#113, FR-018). <see cref="Teach"/> is the
/// voter's teach answer per listed game: true "Needs a teach", false "Knows the game" (FR-016d); it never changes points.
/// <see cref="No"/> are the games marked "Not for me". <see cref="AnyGame"/>: they will play any game but those, and have no
/// ranks or OK marks (FR-021). <see cref="PreferredComplexity"/>: how heavy they would like it, null for no preference (FR-027).
/// </summary>
public sealed record VoterBallot(
    PersonId Voter, IReadOnlyList<GameId> Ranks, IReadOnlyList<GameId> Ok, IReadOnlyDictionary<GameId, bool>? Teach = null,
    IReadOnlyList<GameId>? No = null, bool AnyGame = false, PreferredComplexity? PreferredComplexity = null)
{
    /// <summary>The choices with a game in them, each with its place (0 is 1st), in order.</summary>
    public IEnumerable<(GameId Game, int Place)> Choices => Ranks.Select((g, i) => (g, i)).Where(x => x.g.Value != Guid.Empty);

    /// <summary>Whether the voter ranked the game or ticked it OK.</summary>
    public bool Supports(GameId game) => PlaceOf(game) is not null || Ok.Contains(game);

    /// <summary>The place the voter gave the game (0 is 1st), or null.</summary>
    public int? PlaceOf(GameId game)
    {
        if (game.Value == Guid.Empty)
        {
            return null;
        }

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
/// Slot: how a night's tables are built from the offers and ballots (docs/archive/design.md, Table building).
/// Every strategy gives a draft the organiser can change by hand before publishing. Deterministic.
/// </summary>
public interface ITableBuildingStrategy : IOption
{
    TableProposal Propose(TableBuildingInput input);

    /// <summary>
    /// Whether the strategy reads OK marks. A night that starts with one that does not hides them (FR-016b).
    /// </summary>
    bool UsesOkMarks => true;

    /// <summary>
    /// Whether the strategy reads no ("Not for me") marks. A night that starts with one that does not (STV)
    /// hides the no mark (FR-016b, T297).
    /// </summary>
    bool UsesNoMarks => true;

    /// <summary>The method's plain name on Build tables' method picker (board 16), such as "Points (Borda)".</summary>
    string PlainName => Description.Name;

    /// <summary>One plain sentence on what the method does, under its name on the method picker (board 16).</summary>
    string Plainly => Description.HowItWorks;

    /// <summary>
    /// Why tonight's ballots don't allow the method, or null when they do (T254). Every built method runs on
    /// any ballots: STV counts OK marks as an equal last choice (FR-019b, T281).
    /// </summary>
    string? Disallowed(IReadOnlyList<VoterBallot> ballots) => null;
}
