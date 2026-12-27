using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Contracts;

/// <summary>
/// A game a host offered on a past night; the first of a host's games is their preferred one. <c>Number</c> is which of their
/// games it was; none, or one already in use, takes the lowest free one.
/// </summary>
public sealed record PastNomination(PersonId Host, GameId GameId, int MinPlayers, int MaxPlayers, int? Number = null);

/// <summary>
/// A ballot cast on a past night: its ranked games, each in its own place (an empty id where a place is empty), the games marked
/// OK ("would play"), and whether they said any game instead, and how heavy.
/// </summary>
public sealed record PastBallot(PersonId Voter, IReadOnlyList<GameId> Top, IReadOnlyList<GameId> Happy, bool AnyGame = false,
    PreferredComplexity? PreferredComplexity = null);

/// <summary>What recording a past night's nominations and ballots added and found already there.</summary>
public sealed record PastSelectionOutcome(int NominationsAdded, int NominationsSkipped, int BallotsAdded, int BallotsSkipped);

/// <summary>
/// Driving port: a past night's nominations and ballots (the club import), written straight as they stood, with no
/// phase, policy or notification involved. Only organisers may do it. It only adds what is missing: a host's
/// nomination of a game already there, or a ballot for someone who already has one on that night, is kept as it is.
/// A ballot keeps only the games nominated that night. A dry run counts the same and changes nothing.
/// </summary>
public interface IRecordPastSelection
{
    Task<Result<PastSelectionOutcome>> RecordAsync(
        GameNightId night, IReadOnlyList<PastNomination> nominations, IReadOnlyList<PastBallot> ballots, PersonId organiser, bool dry, CancellationToken ct);
}

/// <summary>A past night's nominations and ballots were brought in by an import. Audited.</summary>
public sealed record PastSelectionRecorded(GameNightId GameNightId, int Nominations, int Ballots, PersonId? Actor) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.Import;
    public string Action => nameof(PastSelectionRecorded);
    public string Subject => GameNightId.ToString();
    public string? Before => null;
    public string? After => $"{Nominations} nominations, {Ballots} ballots";
}
