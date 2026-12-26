using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using GameKnights.Api.Client;
using GameKnights.Library.Contracts;
using GameKnights.Selection.Modes.Democracy.Razor;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Sheet view's Useful links (#113) when what it reads is not what it hoped for: a member's own list that can't be fetched
/// or that BoardGameGeek could not give, and lists read again while someone presses "Show more".
/// </summary>
public class UsefulLinksReadingTests
{
    private const string Add = "Add your BGG username on My account.";
    private const string Change = "To change your list:";

    [Fact]
    public async Task A_member_whose_own_list_doesnt_load_is_told_so_and_not_asked_for_a_username()
    {
        await using var column = await OpenAsync(ApiResult<MyWantToPlayView>.Fail("http-500", "Internal Server Error"), [[1]]);

        Assert.Contains("Your list didn't load.", column.Text());
        Assert.DoesNotContain("Internal Server Error", column.Text());
        Assert.True(column.Text().IndexOf("Try again", StringComparison.Ordinal) < column.Text().IndexOf(Change, StringComparison.Ordinal));
        Assert.Contains(Change, column.Text());
        Assert.Equal([1], column.ItemKeys());
        Assert.DoesNotContain(Add, column.Text());
    }

    [Fact]
    public async Task A_member_whose_list_BoardGameGeek_could_not_give_is_told_why()
    {
        const string why = "BoardGameGeek has no user called \"fake-user\". Check your BGG username on My account.";
        await using var column = await OpenAsync(ApiResult<MyWantToPlayView>.Success(new("fake-user", [], "Failed", null, why)), [[1]]);

        Assert.Contains(why, column.Text());
        Assert.DoesNotContain("Try again", column.Text());
        Assert.Contains(Change, column.Text());
    }

    [Fact]
    public async Task An_answer_given_up_on_is_used_when_it_comes_with_the_list_and_never_over_a_newer_one()
    {
        var answers = new[] { new TaskCompletionSource<ApiResult<MyWantToPlayView>>(), new TaskCompletionSource<ApiResult<MyWantToPlayView>>() };
        var clock = new FakeTimeProvider();
        await using var column = await OpenAsync(new Queue<Task<ApiResult<MyWantToPlayView>>>(answers.Select(a => a.Task)), [[1]], clock);
        // The games don't wait for their own list.
        Assert.Contains("Loading your list…", column.Text());
        Assert.Equal([1], column.ItemKeys());
        GiveUp(clock);
        Assert.Contains(Change, column.Text());
        await column.ClickAsync("Try again", wait: false);

        // The first answer failing says nothing of the second, which is still on its way.
        answers[0].SetResult(ApiResult<MyWantToPlayView>.Fail("http-500", "Internal Server Error"));
        await column.SettleAsync();
        Assert.Contains("Loading your list…", column.Text());

        answers[1].SetResult(ApiResult<MyWantToPlayView>.Success(new(null, [], null, null, null)));
        await column.SettleAsync();
        Assert.Contains(Add, column.Text());
        Assert.Equal([1], column.ItemKeys());
    }

    [Fact]
    public async Task The_first_answer_is_used_when_it_brings_the_list_late_and_does_not_replace_a_newer_one()
    {
        foreach (var newerFirst in new[] { false, true })
        {
            var answers = new[] { new TaskCompletionSource<ApiResult<MyWantToPlayView>>(), new TaskCompletionSource<ApiResult<MyWantToPlayView>>() };
            var clock = new FakeTimeProvider();
            await using var column = await OpenAsync(new Queue<Task<ApiResult<MyWantToPlayView>>>(answers.Select(a => a.Task)), [[1]], clock);
            GiveUp(clock);
            await column.ClickAsync("Try again", wait: false);

            // Only the first has the reason, so what shows tells which one is used.
            void First() => answers[0].SetResult(ApiResult<MyWantToPlayView>.Success(new("fake-user", [], "Failed", null, "The first answer.")));
            void Second() => answers[1].SetResult(ApiResult<MyWantToPlayView>.Success(new(null, [], null, null, null)));
            (newerFirst ? (Action)Second : First)();
            await column.SettleAsync();
            Assert.Equal(!newerFirst, column.Text().Contains("The first answer."));
            Assert.Equal(newerFirst, column.Text().Contains(Add));

            // The newer one replaces the older, never the other way about.
            (newerFirst ? (Action)First : Second)();
            await column.SettleAsync();
            Assert.DoesNotContain("The first answer.", column.Text());
            Assert.Contains(Add, column.Text());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_first_request_whose_connection_is_lost_never_ends_the_page(bool afterTheListLoaded)
    {
        var first = new TaskCompletionSource<HttpResponseMessage>();
        var asked = 0;
        var api = new HttpClubApi(new HttpClient(new Answers(path => path.EndsWith("/api/me/want-to-play", StringComparison.Ordinal)
            ? ++asked == 1 ? first.Task : Json(new MyWantToPlayView(null, [], null, null, null))
            : Json(new ClubWantToPlayView([new(1, "Game 1", null, ["Bella"])], 1, 1, 6)))) { BaseAddress = new("http://localhost/") }, new AnonymousApiIdentity(), null!);
        var clock = new FakeTimeProvider();
        await using var column = await OpenAsync(api, clock);
        if (afterTheListLoaded)
        {
            await column.UntilAsync(() => column.ItemKeys() is [1]);
            GiveUp(clock);
            await column.ClickAsync("Try again");
            Assert.Contains(Add, column.Text());
        }

        first.SetException(new HttpRequestException("Lost"));
        await column.UntilAsync(() => column.Text().Contains(afterTheListLoaded ? Add : "Your list didn't load."));
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.Equal(afterTheListLoaded, column.Text().Contains(Add));
        Assert.Equal([1], column.ItemKeys());
        Assert.Null(column.Ended);
    }

    [Fact]
    public async Task Show_more_shows_each_game_once_when_one_moves_to_the_next_page()
    {
        // Between the two reads game 6 dropped a place, so the second page starts with it again.
        await using var column = await OpenAsync(ApiResult<MyWantToPlayView>.Success(new(null, [], null, null, null)), [[1, 2, 3, 4, 5, 6], [6, 7]]);
        Assert.Contains(Add, column.Text());

        await column.ClickAsync("Show more");

        Assert.Equal([1, 2, 3, 4, 5, 6, 7], column.ItemKeys());
        Assert.DoesNotContain("Show more", column.Text());
    }

    private static Task<LiveComponent> OpenAsync(ApiResult<MyWantToPlayView> mine, int[][] pages) => OpenAsync(new([Task.FromResult(mine)]), pages, TimeProvider.System);

    private static async Task<LiveComponent> OpenAsync(Queue<Task<ApiResult<MyWantToPlayView>>> mine, int[][] pages, TimeProvider clock)
    {
        var api = DispatchProxy.Create<IClubApi, Lists>();
        ((Lists)(object)api).Mine = mine;
        ((Lists)(object)api).Pages = pages;
        return await OpenAsync(api, clock);
    }

    private static async Task<LiveComponent> OpenAsync(IClubApi api, TimeProvider clock)
    {
        var services = new ServiceCollection().AddSingleton(api).AddSingleton<NavigationManager>(new Here()).AddSingleton<IJSRuntime, NoScript>()
            .AddSingleton(clock).AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();
        var column = new LiveComponent(services);
        await column.StartAsync<UsefulLinks>(new() { ["Link"] = "club", ["SignedIn"] = true });
        return column;
    }

    /// <summary>30 seconds, in the steps the part itself waits in.</summary>
    private static void GiveUp(FakeTimeProvider clock)
    {
        clock.Advance(TimeSpan.FromSeconds(0.3));
        clock.Advance(TimeSpan.FromSeconds(9.7));
        clock.Advance(TimeSpan.FromSeconds(20));
    }

    private static Task<HttpResponseMessage> Json<T>(T value) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(value) });

    /// <summary>The API's answers, by the path asked for.</summary>
    private sealed class Answers(Func<string, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => answer(request.RequestUri!.AbsolutePath);
    }

    /// <summary>What members want to play in the pages given, six to a page, and the member's own list.</summary>
    public class Lists : DispatchProxy
    {
        public Queue<Task<ApiResult<MyWantToPlayView>>> Mine { get; set; } = null!;
        public int[][] Pages { get; set; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod!.Name)
            {
                case nameof(IClubApi.GetMyWantToPlayAsync):
                    return Mine.Dequeue();
                case nameof(IClubApi.GetClubWantToPlayAsync):
                    var page = (int)args![Array.FindIndex(targetMethod.GetParameters(), p => p.Name == "page")]!;
                    return Task.FromResult(ApiResult<ClubWantToPlayView>.Success(new(
                        [.. Pages[page - 1].Select(id => new WantToPlayGameView(id, $"Game {id}", null, ["Bella"]))], Pages.Sum(p => p.Length), page, 6)));
                default:
                    throw new NotSupportedException(targetMethod.Name);
            }
        }
    }

    private sealed class Here : NavigationManager
    {
        public Here() => Initialize("http://localhost/", "http://localhost/n/club");
    }
}
