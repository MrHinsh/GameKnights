using GameKnights.SharedKernel.LiveUpdates;

namespace GameKnights.Selection.Contracts;

/// <summary>A live update: how many people ranked one offered game. Counts only, never who (FR-018).</summary>
public sealed record LiveRankedCount(Guid GameId, int Count);

public static class SelectionLiveTopics
{
    public const string RankedCounts = "RankedCounts";

    /// <summary>A night's ranked counts; the message is an <c>IReadOnlyList&lt;LiveRankedCount&gt;</c>.</summary>
    public static LiveTopic RankedCountsFor(Guid gameNightId) => new(RankedCounts, gameNightId);
}
