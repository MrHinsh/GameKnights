using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.LiveUpdates;

namespace GameKnights.Selection.Application;

/// <summary>How many people ranked one offered game. Counts only: never who, never the order (FR-018).</summary>
public sealed record RankedCount(GameId GameId, int Count);

/// <summary>Driven port: pushes ranked counts to everyone watching a game night.</summary>
public interface ILiveVotes
{
    Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct);
}

/// <summary>
/// After votes, the offered games or who is coming change, publish the new ranked counts: a host's own games count only while they are coming (FR-022).
/// The pages that show a night read it again when the counts come, so a change to the waiting list, to a phase or to the published
/// tables, and a night made, cancelled, put back, moved or changed (its venue, end or limits), send them as well, though they change no count (#113).
/// </summary>
public sealed class PublishRankedCounts(ISelectionQueries queries, ILiveVotes live)
    : IDomainEventHandler<VotesChanged>, IDomainEventHandler<GamesOffered>, IDomainEventHandler<NominationWithdrawn>,
      IDomainEventHandler<NominationChanged>, IDomainEventHandler<RegistrationChanged>, IDomainEventHandler<WaitingListChanged>,
      IDomainEventHandler<TablesPublished>, IDomainEventHandler<NominationPreferred>, IDomainEventHandler<PhaseChanged>,
      IDomainEventHandler<PhaseOpened>, IDomainEventHandler<PhaseClosed>, IDomainEventHandler<GameNightCancelled>,
      IDomainEventHandler<GameNightRestored>, IDomainEventHandler<GameNightMoved>, IDomainEventHandler<GameNightChanged>,
      IDomainEventHandler<GameNightOpened>
{
    /// <summary>
    /// A new night: its phases are set up by an earlier handler of the same event, so a page already open on it reads them now.
    /// It has no games yet, so there is nothing to count.
    /// </summary>
    public Task HandleAsync(GameNightOpened domainEvent, CancellationToken cancellationToken) =>
        live.RankedCountsChangedAsync(domainEvent.GameNightId, [], cancellationToken);

    public Task HandleAsync(GameNightRestored domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightMoved domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightChanged domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(NominationPreferred domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PhaseChanged domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PhaseOpened domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PhaseClosed domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightCancelled domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(WaitingListChanged domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(TablesPublished domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(RegistrationChanged domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(NominationChanged domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(VotesChanged domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GamesOffered domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(NominationWithdrawn domainEvent, CancellationToken cancellationToken) =>
        PublishAsync(domainEvent.GameNightId, cancellationToken);

    private async Task PublishAsync(GameNightId night, CancellationToken ct)
    {
        var offered = await queries.GetOfferedGamesAsync(night, ct);
        await live.RankedCountsChangedAsync(night, offered.Select(o => new RankedCount(o.GameId, o.RankedCount)).ToList(), ct);
    }
}

/// <summary><see cref="ILiveVotes"/> over the shared live-updates port.</summary>
public sealed class LiveVotesOverLiveUpdates(ILiveUpdates live) : ILiveVotes
{
    public Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct) =>
        live.PublishAsync<IReadOnlyList<LiveRankedCount>>(
            SelectionLiveTopics.RankedCountsFor(night.Value), counts.Select(c => new LiveRankedCount(c.GameId.Value, c.Count)).ToList(), ct);
}
