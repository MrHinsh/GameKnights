using BoardGameClub.Selection.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;

namespace BoardGameClub.Selection.Application;

/// <summary>How many people ranked one offered game. Counts only: never who, never the order (FR-018).</summary>
public sealed record RankedCount(GameId GameId, int Count);

/// <summary>Driven port: pushes ranked counts to everyone watching a game night.</summary>
public interface ILiveVotes
{
    Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct);
}

/// <summary>After votes or the offered games change, publish the new ranked counts.</summary>
public sealed class PublishRankedCounts(ISelectionQueries queries, ILiveVotes live)
    : IDomainEventHandler<VotesChanged>, IDomainEventHandler<GamesOffered>, IDomainEventHandler<NominationWithdrawn>,
      IDomainEventHandler<NominationChanged>
{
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
