namespace GameKnights.Selection.Contracts;

public sealed record PhaseView(string Kind, DateTimeOffset? OpensAt, DateTimeOffset? ClosesAt, string State);

/// <summary>Someone who picked a game, and at what position (1 = first). Votes are open (FR-018).</summary>
public sealed record PickerView(string FirstName, int Position);

public sealed record BallotInput(IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No);

public sealed record BallotView(Guid PersonId, IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No, DateTimeOffset? UpdatedAt);

public sealed record ScoreView(string GameName, decimal Score, int Supporters, bool Elected, bool Runs);
