using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.Contracts;

/// <summary>
/// The club's settings as Selection's options read them: which option each slot uses and the values
/// today's options take. Selection fills it from the club's settings; options build their own typed
/// settings record from it.
/// </summary>
public sealed record SelectionClubSettings(
    string Mode = "Democracy",
    string VoteScoring = "Borda",
    int MaxNominationsPerHost = 3,
    int MaxRanks = 3,
    decimal BordaFirst = 3,
    decimal BordaSecond = 2,
    decimal BordaThird = 1,
    decimal BordaOk = 0.5m);

/// <summary>The option a selection mode names for each stage.</summary>
public sealed record SelectionStages(string HostSelection, string GameOffering, string ParticipantChoice, string VoteScoring);

/// <summary>Slot: a selection mode, a preset naming the option for each stage.</summary>
public interface ISelectionMode : IOption
{
    SelectionStages Stages(SelectionClubSettings club);
}

/// <summary>Who is asking to host, as host selection sees them.</summary>
public sealed record HostCandidate(bool IsMember, bool IsOrganiser, bool HostCallOpen);

/// <summary>Slot: who hosts a game night.</summary>
public interface IHostSelectionPolicy : IOption
{
    /// <summary>Null when the person may offer to host now; otherwise why not.</summary>
    Refusal? MayHost(HostCandidate candidate, SelectionClubSettings club);
}

/// <summary>A game's player range: BGG's, or the one a host chose.</summary>
public sealed record PlayerRange(int Min, int Max);

/// <summary>An offer of a game as game offering sees it.</summary>
public sealed record OfferState(Guid Id, GameId GameId, bool Preferred, int MinPlayers, int MaxPlayers, IReadOnlyList<ExpansionDto> Expansions);

/// <summary>A new offer the game offering accepted: its players and whether it becomes the host's preferred game.</summary>
public sealed record NewOffer(int MinPlayers, int MaxPlayers, bool Preferred);

/// <summary>Slot: which games are offered for a night, and the rules for offering them.</summary>
public interface IGameOfferingPolicy : IOption
{
    /// <summary>A host offers a game; <paramref name="hostsActive"/> are the host's other offers for the night.</summary>
    Result<NewOffer> Offer(
        IReadOnlyList<OfferState> hostsActive, GameId game, PlayerRange bgg, int? min, int? max, bool preferred, SelectionClubSettings club);

    /// <summary>The most players allowed for an offer, given BGG's range and the offer's expansions.</summary>
    int AllowedMax(OfferState offer, PlayerRange bgg);

    Result<PlayerRange> SetPlayers(OfferState offer, PlayerRange bgg, int min, int max);

    /// <summary>The expansion as it is to be stored, or why it can't be added.</summary>
    Result<ExpansionDto> AddExpansion(OfferState offer, ExpansionDto expansion);

    /// <summary>The expansion to remove and the players once it is gone, or why it can't be removed.</summary>
    Result<(ExpansionDto Removed, PlayerRange Players)> RemoveExpansion(OfferState offer, PlayerRange bgg, string name);
}

/// <summary>Slot: how participants say what they want to play.</summary>
public interface IParticipantChoicePolicy : IOption
{
    /// <summary>Null when the choice is valid; otherwise why not.</summary>
    Refusal? Validate(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, SelectionClubSettings club);
}

/// <summary>A ballot as scoring sees it: ranks already stripped of withdrawn games.</summary>
public sealed record ScoringBallot(PersonId Voter, IReadOnlyList<GameId> Ranks, IReadOnlyCollection<GameId> Ok);

/// <summary>An offered game as scoring sees it. <see cref="MinPlayers"/> is, for example, the STV quota.</summary>
public sealed record ScoringGame(GameId GameId, int MinPlayers);

public sealed record GameScore(GameId GameId, decimal Score, int Supporters, bool Elected, int? ElectedInRound);

/// <summary>
/// Scores in order: best first. The same input always gives the same output. When
/// <see cref="ElectedOnly"/> is set, only games the method elected may run.
/// </summary>
public sealed record ScoreSheet(string Method, IReadOnlyList<GameScore> Games, bool ElectedOnly = false);

/// <summary>What scoring knows besides the ballots: the night's tables and the club's settings.</summary>
public sealed record VoteScoringContext(int Tables, SelectionClubSettings Club);

/// <summary>Slot: how ballots become a score sheet. Every option is deterministic and ballot-order independent.</summary>
public interface IVoteScoringPolicy : IOption
{
    ScoreSheet Score(IReadOnlyList<ScoringGame> games, IReadOnlyList<ScoringBallot> ballots, VoteScoringContext context);
}
