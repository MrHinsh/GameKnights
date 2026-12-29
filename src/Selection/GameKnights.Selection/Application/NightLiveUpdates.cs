using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel.LiveUpdates;

namespace GameKnights.Selection.Application;

/// <summary>Driven port: tells whoever watches a game night what changed on it.</summary>
public interface INightLiveUpdates
{
    /// <summary>Each offered game's ranked count, for anyone listening.</summary>
    Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct);

    /// <summary>A saved ballot, for the app's own pages only: who chose what is shown to people on the night, not to anyone listening.</summary>
    Task BallotSavedAsync(GameNightId night, BallotSaved ballot, CancellationToken ct);

    /// <summary>Any other change: the app's own pages read the night again.</summary>
    Task NightOutOfDateAsync(GameNightId night, CancellationToken ct);
}

/// <summary>
/// Tells the pages open on a night what changed. A saved ballot goes to them whole, so none of them reads the night again for
/// it. Any other change (#113: who is coming, the games offered, the waiting list, a phase, the published tables, the night
/// itself) tells them to read it again. The ranked counts go out after the changes that can alter them alone: a ballot, a
/// nomination made or withdrawn, and who is coming, as a host's own games count only while they are coming (FR-022).
/// </summary>
public sealed class PublishNightChanges(ISelectionQueries queries, INightLiveUpdates live)
    : IDomainEventHandler<VotesChanged>, IDomainEventHandler<GamesOffered>, IDomainEventHandler<NominationWithdrawn>,
      IDomainEventHandler<NominationChanged>, IDomainEventHandler<RegistrationChanged>, IDomainEventHandler<WaitingListChanged>,
      IDomainEventHandler<TablesPublished>, IDomainEventHandler<NominationPreferred>, IDomainEventHandler<PhaseChanged>,
      IDomainEventHandler<PhaseOpened>, IDomainEventHandler<PhaseClosed>, IDomainEventHandler<GameNightCancelled>,
      IDomainEventHandler<GameNightRestored>, IDomainEventHandler<GameNightMoved>, IDomainEventHandler<GameNightChanged>
{
    /// <summary>
    /// The ballot is read as it is now, so the last of several saves is what every page ends on. One that went with a withdrawal,
    /// or that no longer counts, is not a saved ballot: the night is read again.
    /// </summary>
    public async Task HandleAsync(VotesChanged domainEvent, CancellationToken cancellationToken)
    {
        var night = domainEvent.GameNightId;
        if (domainEvent.Channel == Channel.System)
        {
            await CountsAndNightAsync(night, cancellationToken);
            return;
        }

        // Counted from the ballots just read, not worked out a second time.
        var ballots = await queries.GetBallotsAsync(night, cancellationToken);
        var counts = SelectionQueries.CountRanked(
            (await queries.GetOfferedGamesAsync(night, cancellationToken)).Select(o => o.GameId), ballots.Select(b => b.Ranks).ToList());
        await live.RankedCountsChangedAsync(night, counts, cancellationToken);
        if (ballots.FirstOrDefault(b => b.PersonId == domainEvent.PersonId) is not { IsDefault: false } saved)
        {
            await live.NightOutOfDateAsync(night, cancellationToken);
            return;
        }

        await live.BallotSavedAsync(night, new BallotSaved(
            saved.PersonId.Value, Ids(saved.Places ?? saved.Ranks), Ids(saved.Ok), Ids(saved.No), saved.AnyGame, saved.PreferredComplexity?.ToString(),
            saved.UpdatedAt, counts, ballots.Count(b => b.HasChosen)), cancellationToken);
    }

    public Task HandleAsync(GamesOffered domainEvent, CancellationToken cancellationToken) =>
        CountsAndNightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(NominationWithdrawn domainEvent, CancellationToken cancellationToken) =>
        CountsAndNightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(RegistrationChanged domainEvent, CancellationToken cancellationToken) =>
        CountsAndNightAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(NominationChanged domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(NominationPreferred domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(WaitingListChanged domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(TablesPublished domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PhaseChanged domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PhaseOpened domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(PhaseClosed domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightCancelled domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightRestored domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightMoved domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    public Task HandleAsync(GameNightChanged domainEvent, CancellationToken cancellationToken) =>
        live.NightOutOfDateAsync(domainEvent.GameNightId, cancellationToken);

    private async Task CountsAndNightAsync(GameNightId night, CancellationToken ct)
    {
        await live.RankedCountsChangedAsync(night, await queries.GetRankedCountsAsync(night, ct), ct);
        await live.NightOutOfDateAsync(night, ct);
    }

    private static List<Guid> Ids(IReadOnlyList<GameId> games) => games.Select(g => g.Value).ToList();
}

/// <summary><see cref="INightLiveUpdates"/> over the shared live-updates port.</summary>
public sealed class NightLiveUpdates(ILiveUpdates live) : INightLiveUpdates
{
    public Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct) =>
        live.PublishAsync(SelectionLiveTopics.RankedCountsFor(night.Value), counts, ct);

    public Task BallotSavedAsync(GameNightId night, BallotSaved ballot, CancellationToken ct) =>
        live.PublishToPagesAsync(SelectionLiveTopics.BallotSavedFor(night.Value), ballot, ct);

    public Task NightOutOfDateAsync(GameNightId night, CancellationToken ct) =>
        live.PublishToPagesAsync(SelectionLiveTopics.NightOutOfDateFor(night.Value), new NightOutOfDate(night.Value), ct);
}
