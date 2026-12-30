namespace GameKnights.Selection.Contracts;

/// <summary>
/// One saved ballot, as the pages open on its night are told of it, with each game's ranked count and how many people have
/// picked once it was saved. <c>Places</c> holds each choice in its own place, an all-zeros id where one is empty. It holds no
/// teach answer: those are the voter's own. <c>BallotUpdatedAt</c> is when it was saved: a page keeps it only when it is newer
/// than the ballot it holds.
/// </summary>
public sealed record BallotSaved(
    Guid PersonId, IReadOnlyList<Guid> Places, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No, bool AnyGame, string? PreferredComplexity,
    DateTimeOffset BallotUpdatedAt, IReadOnlyList<RankedCount> RankedCounts, int Picked);

/// <summary>A night changed in some way other than a saved ballot: what a page holds of it is to be read again.</summary>
public sealed record NightOutOfDate(Guid GameNightId);
