using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Selection;

public class PublishRankedCountsTests
{
    private static readonly GameNightId Night = GameNightId.New();
    private static readonly GameId A = GameId.New(), B = GameId.New();

    private sealed class StubQueries(bool readable = true) : ISelectionQueries
    {
        public Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct) =>
            !readable ? throw new NotSupportedException() : Task.FromResult<IReadOnlyList<OfferedGameDto>>([new(A, [], 3), new(B, [], 0)]);

        // Not used by the handler.
        public Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
        public Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
        public Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => throw new NotSupportedException();
        public Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct) => Task.FromResult(new RememberedMarksDto([], []));
    }

    [Fact]
    public async Task Saving_votes_publishes_counts_only_for_every_offered_game()
    {
        var live = new RecordingLiveVotes();
        var handler = new PublishRankedCounts(new StubQueries(), live);

        await handler.HandleAsync(new VotesChanged(Night, PersonId.New(), null, Channel.OpenLink, "{}"), TestContext.Current.CancellationToken);

        var (night, counts) = Assert.Single(live.Published);
        Assert.Equal(Night, night);
        Assert.Equal([new RankedCount(A, 3), new RankedCount(B, 0)], counts);
    }

    /// <summary>FR-022: a host's own games count only while they are coming, so watchers get the counts when that changes.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Signing_up_or_withdrawing_publishes_the_counts(bool registered)
    {
        var live = new RecordingLiveVotes();
        var handler = new PublishRankedCounts(new StubQueries(), live);

        await handler.HandleAsync(new RegistrationChanged(Night, PersonId.New(), registered, null, Channel.System), TestContext.Current.CancellationToken);

        Assert.Equal(Night, Assert.Single(live.Published).Night);
    }

    /// <summary>#113: the Reserves List and the published tables are on the same page as the picks, so its watchers hear of them too.</summary>
    [Fact]
    public async Task A_change_to_the_waiting_list_and_published_tables_reach_the_nights_watchers()
    {
        var live = new RecordingLiveVotes();
        var handler = new PublishRankedCounts(new StubQueries(), live);

        await handler.HandleAsync(new WaitingListChanged(Night, PersonId.New(), WaitingListChange.Joined, null, null, Channel.OpenLink), TestContext.Current.CancellationToken);
        await handler.HandleAsync(new TablesPublished(Night, First: false, [], null), TestContext.Current.CancellationToken);

        Assert.Equal([Night, Night], live.Published.Select(p => p.Night));
    }

    /// <summary>#113: a night moved, put back or given another venue, end or limit changes what its open pages say, with nobody waiting or signing up.</summary>
    [Fact]
    public async Task A_night_moved_restored_or_changed_reaches_its_watchers()
    {
        var live = new RecordingLiveVotes();
        var handler = new PublishRankedCounts(new StubQueries(), live);
        async Task HearAsync<T>(T e) where T : IDomainEvent
        {
            var hears = Assert.IsAssignableFrom<IDomainEventHandler<T>>(handler);
            await hears.HandleAsync(e, TestContext.Current.CancellationToken);
        }

        await HearAsync(new GameNightMoved(Night, new(2026, 1, 5), new(2026, 1, 12), null));
        await HearAsync(new GameNightRestored(Night, null));
        await HearAsync(new GameNightChanged(Night, "before", "after", null));

        Assert.Equal([Night, Night, Night], live.Published.Select(p => p.Night));
    }

    /// <summary>#113: a new night's phases are set up after it is made, so the page already open on it hears when they are.</summary>
    [Fact]
    public async Task A_night_opened_reaches_its_watchers()
    {
        var live = new RecordingLiveVotes();
        var hears = Assert.IsAssignableFrom<IDomainEventHandler<GameNightOpened>>(new PublishRankedCounts(new StubQueries(readable: false), live));

        await hears.HandleAsync(new GameNightOpened(Night, new(2026, 1, 5), new(19, 0), new(23, 0), "Hall", null, null), TestContext.Current.CancellationToken);

        var (night, counts) = Assert.Single(live.Published);
        Assert.Equal(Night, night);
        Assert.Empty(counts);
    }

    /// <summary>#113: an open page follows a phase as it opens or closes, by hand and on schedule, a night being cancelled, and a game made preferred.</summary>
    [Fact]
    public async Task A_phase_opening_or_closing_and_a_preferred_game_reach_the_nights_watchers()
    {
        var live = new RecordingLiveVotes();
        var handler = new PublishRankedCounts(new StubQueries(), live);
        async Task HearAsync<T>(T e) where T : IDomainEvent
        {
            var hears = Assert.IsAssignableFrom<IDomainEventHandler<T>>(handler);
            await hears.HandleAsync(e, TestContext.Current.CancellationToken);
        }

        await HearAsync(new PhaseChanged(Night, "Voting", "Closed", null, null));
        await HearAsync(new PhaseOpened(Night, "Voting", null));
        await HearAsync(new PhaseClosed(Night, "Voting"));
        await HearAsync(new GameNightCancelled(Night, null));
        await HearAsync(new NominationPreferred(Night, A, PersonId.New(), null, Channel.SignedIn));

        Assert.Equal([Night, Night, Night, Night, Night], live.Published.Select(p => p.Night));
    }
}
