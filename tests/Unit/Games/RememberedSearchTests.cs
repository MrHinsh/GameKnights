using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Tests.Fakes;

namespace GameKnights.Tests.Unit.Games;

/// <summary>The searches remembered in memory: bounded, asked for once, and nothing kept of a failure.</summary>
public class RememberedSearchTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Func<CancellationToken, Task<RememberedSearch>> Answering(Action asked) => _ =>
    {
        asked();
        return Task.FromResult(new RememberedSearch([new ReferenceSearchHit(1, "Azul", 2017)]));
    };

    public static TheoryData<string> Adapters => ["memory", "fake"];

    private static IRememberedBggSearches Adapter(string name) => name == "fake" ? new FakeRememberedBggSearches() : new MemoryRememberedBggSearches();

    [Theory]
    [MemberData(nameof(Adapters))]
    public async Task The_thousand_and_first_search_drops_the_oldest_alone(string adapter)
    {
        var searches = Adapter(adapter);
        var asked = 0;
        for (var i = 0; i <= IRememberedBggSearches.MaxSearches; i++)
        {
            await searches.GetOrAskAsync($"SEARCH {i}", Answering(() => asked++), Ct);
        }

        Assert.Equal(1001, asked);
        await searches.GetOrAskAsync("SEARCH 1", Answering(() => asked++), Ct);
        await searches.GetOrAskAsync("SEARCH 1000", Answering(() => asked++), Ct);
        Assert.Equal(1001, asked);
        await searches.GetOrAskAsync("SEARCH 0", Answering(() => asked++), Ct);
        Assert.Equal(1002, asked);
    }

    [Theory]
    [MemberData(nameof(Adapters))]
    public async Task A_failure_is_not_remembered_and_no_matches_is(string adapter)
    {
        var searches = Adapter(adapter);
        await Assert.ThrowsAsync<BggUnavailableException>(() => searches.GetOrAskAsync("X", _ => throw new BggUnavailableException("Down."), Ct));

        var asked = 0;
        for (var i = 0; i < 2; i++)
        {
            Assert.Empty((await searches.GetOrAskAsync("X", _ =>
            {
                asked++;
                return Task.FromResult(new RememberedSearch([]));
            }, Ct)).Matches);
        }

        Assert.Equal(1, asked);
    }

    [Fact]
    public async Task Details_asked_for_twice_at_once_are_asked_for_once_and_details_for_a_dropped_search_are_still_given()
    {
        var searches = new MemoryRememberedBggSearches();
        var gate = new TaskCompletionSource();
        var asked = 0;
        async Task<IReadOnlyList<GameReferenceData>> Ask(IReadOnlyCollection<int> ids, CancellationToken ct)
        {
            Interlocked.Increment(ref asked);
            await gate.Task;
            return [FindAGameTests.Data(1, "Azul")];
        }

        var first = searches.GetOrAskDetailsAsync("AZUL", [1, 2], Ask, Ct);
        var second = searches.GetOrAskDetailsAsync("AZUL", [2], Ask, Ct);
        gate.SetResult();

        Assert.Same(await first, await second);
        Assert.Equal(1, asked);
        // The search itself is not held, so nothing is added to it: it is asked for like any new one.
        var search = await searches.GetOrAskAsync("AZUL", Answering(() => { }), Ct);
        Assert.Empty(search.Unknown);
    }
}