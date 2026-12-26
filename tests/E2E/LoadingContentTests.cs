using GameKnights.Screens;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;

namespace GameKnights.Tests.E2E;

/// <summary>The shared loading part (board Loading.dc.html, 2 and 3): what it shows and says in each state and as time passes.</summary>
public class LoadingContentTests
{
    private readonly FakeTimeProvider _clock = new();
    private int _asked;

    [Fact]
    public async Task Loading_says_what_it_loads_then_that_it_is_still_loading_and_the_content_when_it_comes()
    {
        await using var part = await StartAsync(LoadingState.Loading);
        Assert.Contains("Loading your list…", part.Text());
        Assert.DoesNotContain("The content", part.Text());
        Assert.Equal("", part.Role("status"));

        _clock.Advance(TimeSpan.FromSeconds(0.3));
        Assert.Equal("Loading your list…", part.Role("status"));

        _clock.Advance(TimeSpan.FromSeconds(9.6));
        Assert.DoesNotContain("Still", part.Text());
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal("Still loading your list…", part.Role("status"));

        await part.SetAsync(With(LoadingState.Loaded));
        Assert.Equal("Loaded.", part.Role("status"));
        Assert.Contains("The content", part.Text());
        Assert.DoesNotContain("oading your list", part.Text());
    }

    [Fact]
    public async Task A_short_wait_is_not_mentioned_and_content_there_from_the_start_is_just_shown()
    {
        await using var quick = await StartAsync(LoadingState.Loading);
        _clock.Advance(TimeSpan.FromSeconds(0.2));
        await quick.SetAsync(With(LoadingState.Loaded));
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal("The content", quick.Text().Trim());

        await using var there = await StartAsync(LoadingState.Loaded);
        Assert.Equal("The content", there.Text().Trim());
    }

    [Fact]
    public async Task What_failed_says_so_at_once_and_Try_again_asks_the_page_and_starts_the_wait_afresh()
    {
        await using var part = await StartAsync(LoadingState.Loading);
        Assert.DoesNotContain("The rest", part.Text());
        _clock.Advance(TimeSpan.FromSeconds(9));
        await part.SetAsync(With(LoadingState.Failed));
        Assert.Contains("Your list didn't load.", part.Role("alert"));
        Assert.Contains("The rest", part.Text());

        await part.ClickAsync("Try again");
        await part.SetAsync(With(LoadingState.Loading));
        Assert.Equal(1, _asked);
        Assert.Null(part.Role("alert"));
        Assert.Contains("The rest", part.Text());

        // Focus is on the line, which reads it out: the status says only what changes after that.
        _clock.Advance(TimeSpan.FromSeconds(9));
        Assert.Contains("Loading your list…", part.Text());
        Assert.Equal("", part.Role("status"));
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("Still loading your list…", part.Role("status"));

        await part.SetAsync(With(LoadingState.Failed));
        Assert.Contains("Your list didn't load.", part.Role("alert"));
    }

    [Fact]
    public async Task After_30_seconds_it_gives_up_but_still_shows_content_that_comes_later()
    {
        await using var part = await StartAsync(LoadingState.Loading);
        _clock.Advance(TimeSpan.FromSeconds(29.9));
        Assert.Null(part.Role("alert"));
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Contains("Your list didn't load.", part.Role("alert"));

        // The page is still waiting for its first answer: being drawn again doesn't start the wait again.
        await part.SetAsync(With(LoadingState.Loading));
        Assert.Contains("Your list didn't load.", part.Role("alert"));

        await part.ClickAsync("Try again");
        Assert.Null(part.Role("alert"));
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Contains("Your list didn't load.", part.Role("alert"));

        await part.SetAsync(With(LoadingState.Loaded));
        Assert.Contains("The content", part.Text());
        Assert.Null(part.Role("alert"));
    }

    [Fact]
    public async Task Content_that_comes_after_it_was_given_up_on_or_failed_is_said_once()
    {
        await using var part = await StartAsync(LoadingState.Loading);
        _clock.Advance(TimeSpan.FromSeconds(30));
        await part.SetAsync(With(LoadingState.Failed));
        await part.ClickAsync("Try again");
        await part.SetAsync(With(LoadingState.Loading));
        await part.SetAsync(With(LoadingState.Failed));

        // An older answer brings it after the newer one failed.
        await part.SetAsync(With(LoadingState.Loaded));
        Assert.Equal("Loaded.", part.Role("status"));
        Assert.Contains("The content", part.Text());
    }

    [Fact]
    public async Task Its_timer_stops_when_the_page_is_left()
    {
        var clock = new CountedTimers();
        var part = new LiveComponent(Services(clock));
        await part.StartAsync<LoadingContent>(With(LoadingState.Loading));
        Assert.Equal(1, clock.Running);

        await ((IAsyncDisposable)part).DisposeAsync();
        Assert.Equal(0, clock.Running);
    }

    /// <summary>Counts the timers started and not yet disposed.</summary>
    private sealed class CountedTimers : TimeProvider
    {
        public int Running { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Running++;
            return new Counted(this, base.CreateTimer(callback, state, dueTime, period));
        }

        private sealed class Counted(CountedTimers owner, ITimer timer) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => timer.Change(dueTime, period);

            public void Dispose()
            {
                owner.Running--;
                timer.Dispose();
            }

            public ValueTask DisposeAsync()
            {
                owner.Running--;
                return timer.DisposeAsync();
            }
        }
    }

    private Dictionary<string, object?> With(LoadingState state) => new()
    {
        ["What"] = "your list",
        ["State"] = state,
        ["OnTryAgain"] = EventCallback.Factory.Create(this, () => _asked++),
        ["ChildContent"] = (RenderFragment)(b => b.AddContent(0, "The content")),
        ["Unloaded"] = (RenderFragment)(b => b.AddContent(0, "The rest")),
    };

    private static ServiceProvider Services(TimeProvider clock) =>
        new ServiceCollection().AddSingleton(clock).AddSingleton<IJSRuntime, NoScript>().AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();

    private async Task<LiveComponent> StartAsync(LoadingState state)
    {
        var part = new LiveComponent(Services(_clock));
        await part.StartAsync<LoadingContent>(With(state));
        return part;
    }
}
