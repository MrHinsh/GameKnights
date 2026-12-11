using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Contracts;

/// <summary>
/// One line an analysis shows about a draft. Label and Value may name people and games with
/// <see cref="WarningText"/> tokens; the screen turns them into names.
/// </summary>
public sealed record TableAnalysisLine(string Label, string Value, bool Warning = false);

/// <summary>
/// What an analysis reads: the night (offers, ballots, participants), the draft it looks at, and the
/// forecast tables, the night's strategy run on the ballots so far (null when the night builds by hand).
/// </summary>
public sealed record TableAnalysisInput(TableBuildingInput Night, IReadOnlyList<TableDto> Draft, IReadOnlyList<TableDto>? Forecast);

/// <summary>
/// Slot: an analysis shown beside a draft to compare the drafts of different strategies (FR-041, T109).
/// It returns facts only and never changes the tables.
/// </summary>
public interface ITableAnalysis : IOption
{
    IReadOnlyList<TableAnalysisLine> Analyse(TableAnalysisInput input);
}

/// <summary>One analysis of one draft.</summary>
public sealed record TableAnalysisDto(string Name, string DisplayName, IReadOnlyList<TableAnalysisLine> Lines);

/// <summary>A draft with its analyses: the organiser's draft (no proposal id) or a kept proposal.</summary>
public sealed record DraftAnalysesDto(Guid? ProposalId, string Strategy, IReadOnlyList<TableAnalysisDto> Analyses);

/// <summary>Every draft of the night with its analyses (FR-041).</summary>
public sealed record TableAnalysesDto(GameNightId GameNightId, IReadOnlyList<DraftAnalysesDto> Drafts);

/// <summary>
/// The table analyses as the organiser reads them, names in place of ids. The Build tables screen shows
/// none of this until a board for it is approved; the API and the MCP server serve it.
/// </summary>
public sealed record TableAnalysesView(Guid GameNightId, IReadOnlyList<DraftAnalysesView> Drafts);

/// <summary>One draft: "Your draft" or a kept proposal by its strategy, with each analysis's lines.</summary>
public sealed record DraftAnalysesView(Guid? ProposalId, string Draft, IReadOnlyList<TableAnalysisView> Analyses);

public sealed record TableAnalysisView(string Name, string DisplayName, IReadOnlyList<TableAnalysisLine> Lines);
