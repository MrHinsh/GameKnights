using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Selection.Contracts;

/// <summary>
/// The club's settings as Selection's options read them: which option each slot uses and the values
/// today's options take. Selection fills it from the club's settings; options build their own typed
/// settings record from it. The points per rank are Seating's (#117): only a night opened before then carries the
/// points Selection stored for it; every other night has none here, and Seating holds them. An empty mode names none:
/// Selection then runs the first mode the host registers, so no mode's name is written here.
/// </summary>
public sealed record SelectionClubSettings(
    string Mode = "",
    int MaxNominationsPerHost = 3,
    int MaxRanks = 3,
    decimal? BordaFirst = null,
    decimal? BordaSecond = null,
    decimal? BordaThird = null,
    decimal? BordaOk = null);

/// <summary>The option a selection mode names for each stage.</summary>
public sealed record SelectionStages(string HostSelection, string GameOffering, string ParticipantChoice);

/// <summary>Slot: a selection mode, a preset naming the option for each stage.</summary>
public interface ISelectionMode : IOption
{
    SelectionStages Stages(SelectionClubSettings club);

    /// <summary>The night's phases, in the order they run, one for each purpose, each named by its id and with the stage that runs it.</summary>
    IReadOnlyList<ModePhase> Phases(SelectionClubSettings club);

    /// <summary>
    /// How My picks fills places. True: its Pick button puts a game in the next place. False: it has 1st, 2nd and 3rd
    /// buttons, so a place may stay empty. A ballot holds exact places either way. My picks and get_my_picks ask this,
    /// never the mode's name.
    /// </summary>
    bool PicksFillInOrder { get; }
}

/// <summary>Who is asking to host, as host selection sees them.</summary>
public sealed record HostCandidate(bool IsMember, bool IsOrganiser, bool HostCallOpen);

/// <summary>Slot: who hosts a game night.</summary>
public interface IHostSelectionPolicy : IOption
{

    /// <summary>The member messages this option sends for the phase it runs; none unless it declares some.</summary>
    IReadOnlyList<PhaseMessage> Messages => [];
    /// <summary>Null when the person may nominate games now; otherwise why not.</summary>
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

    /// <summary>The member messages this option sends for the phase it runs; none unless it declares some.</summary>
    IReadOnlyList<PhaseMessage> Messages => [];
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

    /// <summary>The member messages this option sends for the phase it runs; none unless it declares some.</summary>
    IReadOnlyList<PhaseMessage> Messages => [];
    /// <summary>Null when the choice is valid; otherwise why not.</summary>
    Refusal? Validate(
        IReadOnlyList<GameId> ranks, IReadOnlyCollection<GameId> ok, IReadOnlyCollection<GameId> no,
        IReadOnlySet<GameId> offered, SelectionClubSettings club);
}
