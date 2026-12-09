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
