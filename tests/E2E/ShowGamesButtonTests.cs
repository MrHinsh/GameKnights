using System.Text.RegularExpressions;
using GameKnights.Screens;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.E2E;

/// <summary>The button of a phone's Filters sheet (board FilterSheet.dc.html): what it shows and says while its count loads, and when it doesn't.</summary>
public class ShowGamesButtonTests
{
    private readonly FakeTimeProvider _clock = new();
    private int _pressed;

    [Theory]
    [InlineData(0, "Show 0 games")]
    [InlineData(1, "Show 1 game")]
    [InlineData(2730, "Show 2,730 games")]
    [InlineData(null, "Show games")]
    public async Task A_count_already_there_is_shown_and_not_said(int? count, string words)
    {
        await using var button = await StartAsync(LoadingState.Loaded, 0, count);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(words, Shown(button));
        Assert.Equal("", button.Role("status"));
    }

    [Fact]
    public async Task A_quick_count_is_said_with_no_Loading_and_the_same_count_is_said_again()
    {
        await using var button = await StartAsync(LoadingState.Loaded, 0, 5);
        foreach (var ask in new[] { 1, 2 })
        {
            await button.SetAsync(With(LoadingState.Loading, ask));
            Assert.Equal("Show games", Shown(button));
            Assert.Equal("", button.Role("status"));
            _clock.Advance(TimeSpan.FromSeconds(0.9));
            Assert.Equal("", button.Role("status"));
            await button.SetAsync(With(LoadingState.Loaded, ask, 5));
            Assert.Equal("5 games", button.Role("status"));
        }
    }

    [Fact]
    public async Task Loading_is_said_once_after_a_second_however_many_choices_are_made()
    {
        await using var button = await StartAsync(LoadingState.Loaded, 0, 5);
        await button.SetAsync(With(LoadingState.Loading, 1));
        _clock.Advance(TimeSpan.FromSeconds(0.6));
        await button.SetAsync(With(LoadingState.Loading, 2));
        _clock.Advance(TimeSpan.FromSeconds(0.4));
        Assert.Equal("Loading…", button.Role("status"));

        // Never emptied and filled again, which would say it twice.
        await button.SetAsync(With(LoadingState.Loading, 3));
        Assert.Equal("Loading…", button.Role("status"));
        await button.SetAsync(With(LoadingState.Loaded, 3, 1));
        Assert.Equal("1 game", button.Role("status"));
    }

    [Fact]
    public async Task After_30_seconds_from_the_latest_choice_it_did_not_load_and_a_new_choice_waits_afresh()
    {
        await using var button = await StartAsync(LoadingState.Loading, 1);
        _clock.Advance(TimeSpan.FromSeconds(20));
        await button.SetAsync(With(LoadingState.Loading, 2));
        _clock.Advance(TimeSpan.FromSeconds(29.9));
        Assert.Equal("Show games", Shown(button));
        _clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal("Show games The count didn't load", Shown(button));
        Assert.Equal("The count didn't load.", button.Role("status"));

        await button.SetAsync(With(LoadingState.Loading, 3));
        Assert.Equal("Show games", Shown(button));
        Assert.Equal("", button.Role("status"));
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal("Show games The count didn't load", Shown(button));

        // The count for those same choices comes after all.
        await button.SetAsync(With(LoadingState.Loaded, 3, 12));
        Assert.Equal("Show 12 games", Shown(button));
        Assert.Equal("12 games", button.Role("status"));
    }

    [Fact]
    public async Task A_failure_says_so_at_once_and_it_can_be_pressed_while_it_waits()
    {
        await using var button = await StartAsync(LoadingState.Loading, 1);
        await button.ClickAsync("Show games");
        await button.SetAsync(With(LoadingState.Failed, 1));
        Assert.Equal("Show games The count didn't load", Shown(button));
        Assert.Equal("The count didn't load.", button.Role("status"));
        await button.SetAsync(With(LoadingState.Loaded, 2, 3));
        await button.ClickAsync("Show 3 games");
        Assert.Equal(2, _pressed);
    }

    /// <summary>The button's own words, without what is only said.</summary>
    private static string Shown(LiveComponent button)
    {
        var (all, said) = (button.Text().Trim(), button.Role("status") ?? "");
        return Regex.Replace(all[..(all.Length - said.Length)], @"(<[^>]*>|\s)+", " ").Trim();
    }

    private Dictionary<string, object?> With(LoadingState state, int asked, int? count = null) => new()
    {
        ["State"] = state,
        ["Asked"] = asked,
        ["Count"] = count,
        ["OnShow"] = EventCallback.Factory.Create(this, () => _pressed++),
    };

    private async Task<LiveComponent> StartAsync(LoadingState state, int asked, int? count = null)
    {
        var button = new LiveComponent(new ServiceCollection().AddSingleton<TimeProvider>(_clock).BuildServiceProvider());
        await button.StartAsync<ShowGamesButton>(With(state, asked, count));
        return button;
    }
}
