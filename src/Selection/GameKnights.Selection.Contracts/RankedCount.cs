using GameKnights.SharedKernel.LiveUpdates;

namespace GameKnights.Selection.Contracts;

/// <summary>How many people ranked one offered game, as asked for and as a live update. Counts only: never who, never the order (FR-018).</summary>
public sealed record RankedCount(Guid GameId, int Count);

public static class SelectionLiveTopics
{
    public const string RankedCounts = "RankedCounts";
    public const string BallotSaved = "BallotSaved";
    public const string NightOutOfDate = "NightOutOfDate";

    /// <summary>A night's ranked counts, for anyone listening; the message is an <c>IReadOnlyList&lt;RankedCount&gt;</c>.</summary>
    public static LiveTopic RankedCountsFor(Guid gameNightId) => new(RankedCounts, gameNightId);

    /// <summary>Each ballot saved for a night, for the app's own pages only; the message is a <see cref="Contracts.BallotSaved"/>.</summary>
    public static LiveTopic BallotSavedFor(Guid gameNightId) => new(BallotSaved, gameNightId);

    /// <summary>Every other change to a night, for the app's own pages only; the message is a <see cref="Contracts.NightOutOfDate"/>.</summary>
    public static LiveTopic NightOutOfDateFor(Guid gameNightId) => new(NightOutOfDate, gameNightId);
}
