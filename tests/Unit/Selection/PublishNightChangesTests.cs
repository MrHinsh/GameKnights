using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Selection;

public class PublishNightChangesTests
{
    private static readonly GameNightId Night = GameNightId.New();
    private static readonly GameId A = GameId.New(), B = GameId.New();
    private static readonly PersonId Voter = PersonId.New(), Host = PersonId.New();
    private static readonly DateTimeOffset SavedAt = new(2026, 1, 5, 19, 0, 0, TimeSpan.Zero);

    private readonly RecordingNightLiveUpdates _live = new();

    private PublishNightChanges Publishing() => new(new InMemorySelection
    {
        Offered = [new(A, []), new(B, [])],
        Ballots =
        [
            new(Voter, [A], [B], [], Channel.OpenLink, false, SavedAt, new Dictionary<GameId, TeachAnswer> { [A] = TeachAnswer.NeedsTeach },
                Places: [new GameId(Guid.Empty), A]),
            new(Host, [A], [], [], Channel.System, false, SavedAt, IsDefault: true),
            new(PersonId.New(), [], [], [], Channel.OpenLink, false, SavedAt, AnyGame: true, PreferredComplexity: PreferredComplexity.Light),
            new(PersonId.New(), [], [A], [], Channel.OpenLink, false, SavedAt),
        ],
    }, _live);

    private async Task HearAsync<T>(T e) where T : IDomainEvent =>
        await Assert.IsAssignableFrom<IDomainEventHandler<T>>(Publishing()).HandleAsync(e, TestContext.Current.CancellationToken);

    /// <summary>The ranked counts go to anyone listening; who chose what goes to the app's own pages, whole, so none of them reads the night for it.</summary>
    [Fact]
    public async Task A_saved_ballot_goes_to_the_pages_whole_and_only_its_counts_to_everyone()
    {
        await HearAsync(new VotesChanged(Night, Voter, null, Channel.OpenLink, "{}"));

        RankedCount[] counts = [new(A.Value, 2), new(B.Value, 0)];
        var (night, sent) = Assert.Single(_live.Counts);
        Assert.Equal(Night, night);
        Assert.Equal(counts, sent);
        var (on, ballot) = Assert.Single(_live.Ballots);
        Assert.Equal(Night, on);
        Assert.Equal(Voter.Value, ballot.PersonId);
        Assert.Equal([Guid.Empty, A.Value], ballot.Places);
        Assert.Equal([B.Value], ballot.Ok);
        Assert.Empty(ballot.No);
        Assert.False(ballot.AnyGame);
        Assert.Equal(SavedAt, ballot.BallotUpdatedAt);
        Assert.Equal(counts, ballot.RankedCounts);
        // Picks or any game; an OK mark alone is not having picked.
        Assert.Equal(3, ballot.Picked);
        Assert.Empty(_live.OutOfDate);
    }

    /// <summary>A teach answer is the voter's own (FR-016d): the message has nowhere to hold one.</summary>
    [Fact]
    public void No_message_can_hold_a_teach_answer() =>
        Assert.DoesNotContain(typeof(BallotSaved).GetProperties(), p => p.Name.Contains("Teach", StringComparison.OrdinalIgnoreCase));

    /// <summary>The ballot has gone with a withdrawal, or a host's own games stand in for them again: there is no saved ballot to give.</summary>
    [Fact]
    public async Task A_ballot_that_went_with_a_withdrawal_tells_the_pages_to_read_again()
    {
        await HearAsync(new VotesChanged(Night, Voter, null, Channel.System, "{}"));
        await HearAsync(new VotesChanged(Night, Host, null, Channel.OpenLink, "{}"));
        await HearAsync(new VotesChanged(Night, PersonId.New(), null, Channel.OpenLink, "{}"));

        Assert.Empty(_live.Ballots);
        Assert.Equal([Night, Night, Night], _live.OutOfDate);
        Assert.Equal(3, _live.Counts.Count);
    }

    /// <summary>#45: a ballot that went with a withdrawal has nothing to give, so the night's ballots are read once, for the counts alone.</summary>
    [Fact]
    public async Task A_ballot_that_went_with_a_withdrawal_does_not_read_the_ballots_to_look_for_it()
    {
        await new PublishNightChanges(new BallotsNotToBeRead { Offered = [new(A, [])] }, _live)
            .HandleAsync(new VotesChanged(Night, Voter, null, Channel.System, "{}"), TestContext.Current.CancellationToken);

        var (night, counts) = Assert.Single(_live.Counts);
        Assert.Equal(Night, night);
        Assert.Equal([new RankedCount(A.Value, 0)], counts);
        Assert.Equal([Night], _live.OutOfDate);
        Assert.Empty(_live.Ballots);
    }

    private sealed class BallotsNotToBeRead : InMemorySelection
    {
        public override Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) =>
            throw new InvalidOperationException("The night's ballots were read.");
    }

    /// <summary>#45: whether the saver's ballot still counts or not, the ballots are read once, and the counts come from them.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_saved_ballot_reads_the_nights_ballots_once(bool stillCounts)
    {
        var night = new ReadOnce
        {
            Offered = [new(A, [])],
            Ballots = [new(stillCounts ? Voter : Host, [A], [], [], Channel.OpenLink, false, SavedAt)],
        };
        await new PublishNightChanges(night, _live).HandleAsync(new VotesChanged(Night, Voter, null, Channel.OpenLink, "{}"), TestContext.Current.CancellationToken);

        Assert.Equal(1, night.Reads);
        Assert.Equal([new RankedCount(A.Value, 1)], Assert.Single(_live.Counts).Counts);
        Assert.Equal((stillCounts ? 1 : 0, stillCounts ? 0 : 1), (_live.Ballots.Count, _live.OutOfDate.Count));
    }

    /// <summary>Counts both queries that read the night's ballots.</summary>
    private sealed class ReadOnce : InMemorySelection
    {
        public int Reads { get; private set; }

        public override Task<IReadOnlyList<RankedCount>> GetRankedCountsAsync(GameNightId night, CancellationToken ct) => Read(base.GetRankedCountsAsync(night, ct));
        public override Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => Read(base.GetBallotsAsync(night, ct));

        private T Read<T>(T answer)
        {
            Reads++;
            return answer;
        }
    }

    /// <summary>A nomination made or withdrawn, and who is coming (FR-022), can alter the counts, so everyone listening gets them.</summary>
    [Fact]
    public async Task A_change_that_can_alter_the_counts_sends_them_and_has_the_pages_read_again()
    {
        await HearAsync(new RegistrationChanged(Night, Voter, true, null, Channel.System));
        await HearAsync(new RegistrationChanged(Night, Voter, false, null, Channel.System));
        await HearAsync(new GamesOffered(Night, A, Host));
        await HearAsync(new NominationWithdrawn(Night, A, Host, null, Channel.SignedIn));

        Assert.Equal([Night, Night, Night, Night], _live.OutOfDate);
        Assert.Equal([Night, Night, Night, Night], _live.Counts.Select(c => c.Night));
        Assert.Empty(_live.Ballots);
    }

    /// <summary>
    /// #113: an open page follows the waiting list, the published tables, a phase opening or closing, by hand and on schedule, a
    /// game made preferred, and a night moved, put back, cancelled or changed. None can alter a count, so nobody listening hears.
    /// </summary>
    [Fact]
    public async Task Any_other_change_has_the_pages_read_again_and_sends_no_counts()
    {
        await HearAsync(new WaitingListChanged(Night, Voter, WaitingListChange.Joined, null, null, Channel.OpenLink));
        await HearAsync(new TablesPublished(Night, First: false, [], null));
        await HearAsync(new NominationPreferred(Night, A, Host, null, Channel.SignedIn));
        await HearAsync(new PhaseChanged(Night, "Voting", "Closed", null, null));
        await HearAsync(new PhaseOpened(Night, "Voting", null));
        await HearAsync(new PhaseClosed(Night, "Voting"));
        await HearAsync(new GameNightCancelled(Night, null));
        await HearAsync(new GameNightRestored(Night, null));
        await HearAsync(new GameNightMoved(Night, new(2026, 1, 5), new(2026, 1, 12), null));
        await HearAsync(new GameNightChanged(Night, "before", "after", null));

        Assert.Equal(Enumerable.Repeat(Night, 10), _live.OutOfDate);
        Assert.Empty(_live.Counts);
        Assert.Empty(_live.Ballots);
    }
}
