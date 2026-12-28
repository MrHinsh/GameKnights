using GameKnights.SharedKernel.LiveUpdates;

namespace GameKnights.Selection.Contracts;

/// <summary>How many people ranked one offered game, as asked for and as a live update. Counts only: never who, never the order (FR-018).</summary>
public sealed record RankedCount(Guid GameId, int Count);

public static class SelectionLiveTopics
{
    public const string RankedCounts = "RankedCounts";

    /// <summary>A night's ranked counts; the message is an <c>IReadOnlyList&lt;RankedCount&gt;</c>.</summary>
    public static LiveTopic RankedCountsFor(Guid gameNightId) => new(RankedCounts, gameNightId);
}
