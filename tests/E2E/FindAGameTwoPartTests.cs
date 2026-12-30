using System.Collections.Concurrent;
using System.Reflection;
using GameKnights.Games.Reference.Recorded;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>A sample club of its own, on a BGG that can be held up or taken down.</summary>
public sealed class FinderApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-find-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;
    private IPlaywright _playwright = null!;

    public IBrowser Browser { get; private set; } = null!;
    public string BaseUrl { get; private set; } = "";
    public FakeGameReference Bgg { get; } = new();
    public Waiters Searches { get; } = new();

    /// <summary>Each search the site was asked for: its text, and which part of the answer.</summary>
    public ConcurrentQueue<(string Text, bool ClubGamesOnly, bool OtherBggGamesOnly)> Asked { get; } = new();

    /// <summary>The site's Find a game, noting each search.</summary>
    public class NotedFindAGame : DispatchProxy
    {
        private IFindAGame _inner = null!;
        private FinderApp _app = null!;

        public static IFindAGame Around(IFindAGame inner, FinderApp app)
        {
            var proxy = Create<IFindAGame, NotedFindAGame>();
            (((NotedFindAGame)(object)proxy)._inner, ((NotedFindAGame)(object)proxy)._app) = (inner, app);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name == nameof(IFindAGame.SearchAsync))
            {
                _app.Asked.Enqueue(((string)args![0]!, (bool)args[1]!, (bool)args[2]!));
            }

            return targetMethod.Invoke(_inner, args);
        }
    }

    /// <summary>The site's remembered searches, counting who is waiting for BoardGameGeek.</summary>
    public sealed class Waiters : IRememberedBggSearches
    {
        private readonly MemoryRememberedBggSearches _held = new();
        private int _waiting;

        public int Waiting => Volatile.Read(ref _waiting);

        public Task<RememberedSearch> GetOrAskAsync(string key, Func<CancellationToken, Task<RememberedSearch>> ask, CancellationToken ct) =>
            CountedAsync(_held.GetOrAskAsync(key, ask, ct));

        public Task<IReadOnlyList<GameReferenceData>> GetOrAskDetailsAsync(
            string key, IReadOnlyCollection<int> bggIds, Func<IReadOnlyCollection<int>, CancellationToken, Task<IReadOnlyList<GameReferenceData>>> ask, CancellationToken ct) =>
            CountedAsync(_held.GetOrAskDetailsAsync(key, bggIds, ask, ct));

        private async Task<T> CountedAsync<T>(Task<T> answer)
        {
            Interlocked.Increment(ref _waiting);
            try
            {
                return await answer;
            }
            finally
            {
                Interlocked.Decrement(ref _waiting);
            }
        }
    }

    public IServiceProvider Services => _factory.Services;

    public async ValueTask InitializeAsync()
    {
        foreach (var game in RecordedBggStub.Catalogue)
        {
            Bgg.Games[game.BggId] = game;
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .ConfigureTestServices(s => s.AddSingleton<IGameReference>(Bgg).AddSingleton<IRememberedBggSearches>(Searches)
                .AddScoped<IFindAGame>(sp => NotedFindAGame.Around(ActivatorUtilities.CreateInstance<FindAGame>(sp), this))));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Browser.DisposeAsync();
        _playwright.Dispose();
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            File.Delete(_db);
        }
        catch (IOException)
        {
        }
    }
}

/// <summary>
/// Find a game on Host games answers in two parts: the club's own games at once, then BoardGameGeek's others at the end of the
/// same list, whether the host is signed in or came through the club link.
/// </summary>
[Collection(AppCollection.Name)]
public sealed class FindAGameTwoPartTests(FinderApp app) : IClassFixture<FinderApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static int _bggId = 700_000;

    /// <summary>Phone and desktop, signed in on the Night page and through the club link on Sheet view.</summary>
    public static TheoryData<int, int, bool> Hosts => new() { { 375, 812, false }, { 1280, 900, false }, { 375, 812, true }, { 1280, 900, true } };

    public static TheoryData<int, int> Sizes => new() { { 375, 812 }, { 1280, 900 } };

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = app.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    /// <summary>A game only BGG knows; with <paramref name="inClub"/>, one the club has saved too.</summary>
    private async Task<int> GameAsync(string name, bool inClub = false)
    {
        var id = Interlocked.Increment(ref _bggId);
        app.Bgg.Games[id] = new GameReferenceData(id, name, null, 2, 4, 3, 45, 2.1m, 7.5m, GameTypes: [inClub ? GameTypes.Family : GameTypes.Party]);
        if (inClub)
        {
            Assert.True((await UseAsync(sp => sp.GetRequiredService<IFindAGame>().GetOrFetchAsync(id, Ct))).IsSuccess);
        }

        return id;
    }

    private static string Word() => "Zeb" + Guid.NewGuid().ToString("N")[..6];

    private async Task<IPage> HostGamesAsync(int width, int height, bool byLink)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = width < 768, HasTouch = width < 768 })).NewPageAsync();
        page.SetDefaultTimeout(15000);
        var (link, night) = await UseAsync(async sp => (
            Uri.EscapeDataString(await sp.GetRequiredService<IClubLink>().GetTokenAsync(Ct)),
            (await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct)).OrderBy(n => n.Date).ElementAt(1).Id.Value)); // its Host call is open
        if (byLink)
        {
            var person = await UseAsync(async sp =>
                (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync("Finder" + Guid.NewGuid().ToString("N")[..6], null, SharedKernel.Events.Channel.OpenLink, Ct)).Value!.Id.Value);
            await page.GotoAsync($"{app.BaseUrl}/attend/remember?link={link}&person={person}&returnUrl=%2F");
            await page.GotoAsync($"{app.BaseUrl}/n/{link}/nights/{night}?host=1&view=whole-night");
            await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        }
        else
        {
            await page.GotoAsync(app.BaseUrl + "/host-call");
            await page.GetByRole(AriaRole.Button, new() { Name = "Casey Host" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
            await page.GotoAsync($"{app.BaseUrl}/n/{link}/nights/{night}?host=1&view=guided");
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        }

        return page;
    }

    private static async Task SearchAsync(IPage page, string text)
    {
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync(text);
        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
    }

    private static ILocator Line(IPage page) => page.Locator(".found-line");

    private static ILocator Names(IPage page) => page.GetByRole(AriaRole.List, new() { Name = "Search results" }).Locator("h4");

    private static Task SaysAsync(IPage page, string words) => Assertions.Expect(Line(page)).ToHaveTextAsync(words);

    private static async Task ShotAsync(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("FIND_SHOTS") is { Length: > 0 } folder)
        {
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name + ".png"), FullPage = true });
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task The_clubs_games_show_at_once_and_BGGs_join_the_end_without_moving_them(int width, int height, bool byLink)
    {
        var word = Word();
        await GameAsync($"{word} of the club", inClub: true);
        await GameAsync($"A {word} only on BGG");
        var page = await HostGamesAsync(width, height, byLink);
        var bgg = app.Bgg.Hold();
        try
        {
            await SearchAsync(page, word);

            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} of the club"]);
            await SaysAsync(page, "1 of 1 game found. Asking BoardGameGeek for more…");
            // It can be offered while BoardGameGeek is still being asked.
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Nominate {word} of the club" })).ToBeEnabledAsync();
            var before = await Names(page).First.BoundingBoxAsync();
            await ShotAsync(page, $"asking-{width}-{(byLink ? "link" : "signed-in")}");

            bgg.SetResult();
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} of the club", $"A {word} only on BGG"]);
            await SaysAsync(page, "2 of 2 games found.");
            // Each part is asked for once, so the club's games are not loaded twice.
            Assert.Equal([(word, true, false), (word, false, true)], app.Asked.Where(a => a.Text == word));
            var after = await Names(page).First.BoundingBoxAsync();
            Assert.Equal((before!.X, before.Y), (after!.X, after.Y));
            await Assertions.Expect(page.Locator(byLink ? "[data-sheet-live]" : "[data-live]")).ToHaveTextAsync("1 more game added at the end.");
            await MyPagesTests.NoSideScrollAsync(page);
            await ShotAsync(page, $"found-{width}-{(byLink ? "link" : "signed-in")}");
        }
        finally
        {
            bgg.TrySetResult();
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_game_is_nominated_while_BoardGameGeek_is_still_being_asked(int width, int height)
    {
        var word = Word();
        await GameAsync($"{word} of the club", inClub: true);
        var page = await HostGamesAsync(width, height, byLink: false);
        var bgg = app.Bgg.Hold();
        try
        {
            await SearchAsync(page, word);
            await page.GetByRole(AriaRole.Button, new() { Name = $"Nominate {word} of the club" }).ClickAsync();

            await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Your nominations" })).ToContainTextAsync($"{word} of the club");
        }
        finally
        {
            bgg.TrySetResult();
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task When_BoardGameGeek_does_not_answer_the_clubs_games_stay_and_Try_again_asks_it_again(int width, int height)
    {
        var word = Word();
        await GameAsync($"{word} of the club", inClub: true);
        await GameAsync($"A {word} only on BGG");
        var page = await HostGamesAsync(width, height, byLink: false);
        app.Bgg.Down = true;
        try
        {
            await SearchAsync(page, word);
            await Assertions.Expect(Line(page)).ToContainTextAsync("1 of 1 game found. BoardGameGeek didn't answer.");
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} of the club"]);
            await ShotAsync(page, $"no-answer-{width}");

            app.Bgg.Down = false;
            await Line(page).GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} of the club", $"A {word} only on BGG"]);
            await SaysAsync(page, "2 of 2 games found.");

            // Nothing in the club by that name: the host can add it themselves.
            app.Bgg.Down = true;
            await SearchAsync(page, Word());
            await Assertions.Expect(Line(page)).ToContainTextAsync("BoardGameGeek didn't answer. Try again, or add the game yourself.");
            await Assertions.Expect(Names(page)).ToHaveCountAsync(0);
        }
        finally
        {
            app.Bgg.Down = false;
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task Try_again_lists_a_game_someone_else_saved_meanwhile_at_the_end_and_none_twice(int width, int height, bool byLink)
    {
        var word = Word();
        var page = await HostGamesAsync(width, height, byLink);
        app.Bgg.Down = true;
        try
        {
            // Nothing in the club by that name yet.
            await SearchAsync(page, word);
            await Assertions.Expect(Line(page)).ToContainTextAsync("BoardGameGeek didn't answer. Try again, or add the game yourself.");
            app.Bgg.Down = false;
            await GameAsync($"{word} B", inClub: true);
            await Line(page).GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} B"]);

            // Games already listed keep their places.
            app.Bgg.Down = true;
            await SearchAsync(page, word[..^1]);
            await Assertions.Expect(Line(page)).ToContainTextAsync("1 of 1 game found. BoardGameGeek didn't answer.");
            app.Bgg.Down = false;
            await GameAsync($"{word} A", inClub: true);
            await Line(page).GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} B", $"{word} A"]);
        }
        finally
        {
            app.Bgg.Down = false;
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_new_search_drops_the_one_before_and_a_filter_searches_for_nothing_again(int width, int height)
    {
        string first = Word(), second = Word();
        await GameAsync($"{first} of the club", inClub: true);
        await GameAsync($"{second} of the club", inClub: true);
        await GameAsync($"A {second} only on BGG");
        var page = await HostGamesAsync(width, height, byLink: false);
        var bgg = app.Bgg.Hold();
        try
        {
            await SearchAsync(page, first);
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{first} of the club"]);
            await SearchAsync(page, second);
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{second} of the club"]);
            bgg.SetResult();
            await SaysAsync(page, "2 of 2 games found.");
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{second} of the club", $"A {second} only on BGG"]);

            var calls = app.Bgg.Calls;
            var find = page.Locator("section[aria-labelledby=find]");
            if (width < 768)
            {
                await find.GetByRole(AriaRole.Button, new() { NameRegex = new("^Filters") }).ClickAsync();
                var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
                await sheet.GetByRole(AriaRole.Button, new() { Name = "Party", Exact = true }).ClickAsync();
                await sheet.GetByRole(AriaRole.Button, new() { Name = "Show 1 game", Exact = true }).ClickAsync();
            }
            else
            {
                await find.GetByRole(AriaRole.Button, new() { Name = "Game type ▾" }).ClickAsync();
                var menu = page.GetByRole(AriaRole.Dialog, new() { Name = "Game type" });
                await menu.GetByRole(AriaRole.Checkbox, new() { Name = "Party", Exact = true }).CheckAsync();
                await menu.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
            }

            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"A {second} only on BGG"]);
            await SaysAsync(page, "1 of 2 games found.");
            Assert.Equal(calls, app.Bgg.Calls);
        }
        finally
        {
            bgg.TrySetResult();
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_game_already_listed_keeps_its_row_when_BoardGameGeek_says_it_is_an_expansion(int width, int height, bool byLink)
    {
        var word = Word();
        var expansion = await GameAsync($"{word} 1: More of it", inClub: true);
        var game = await GameAsync($"{word} 2", inClub: true);
        var other = await GameAsync($"A {word} only on BGG");
        var page = await HostGamesAsync(width, height, byLink);
        app.Bgg.SearchHits = [new(expansion, $"{word} 1: More of it", null, AddOn: true), new(game, $"{word} 2", null), new(other, $"A {word} only on BGG", null)];
        var bgg = app.Bgg.Hold();
        try
        {
            await SearchAsync(page, word);
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} 1: More of it", $"{word} 2"]);

            bgg.SetResult();

            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} 1: More of it", $"{word} 2", $"A {word} only on BGG"]);
            await SaysAsync(page, "3 of 3 games found.");
            // It is left out of every later search.
            await SearchAsync(page, word.ToUpperInvariant());
            await SaysAsync(page, "2 of 2 games found.");
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"A {word} only on BGG", $"{word} 2"]);
        }
        finally
        {
            bgg.TrySetResult();
            app.Bgg.SearchHits = null;
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task Leaving_the_page_stops_waiting_for_BoardGameGeek(int width, int height, bool byLink)
    {
        var word = Word();
        await GameAsync($"{word} of the club", inClub: true);
        var page = await HostGamesAsync(width, height, byLink);
        var bgg = app.Bgg.Hold();
        try
        {
            await SearchAsync(page, word);
            await SaysAsync(page, "1 of 1 game found. Asking BoardGameGeek for more…");
            await WaitingAsync(1);

            await page.GotoAsync(app.BaseUrl + "/privacy");

            await WaitingAsync(0);
        }
        finally
        {
            bgg.TrySetResult();
        }
    }

    private async Task WaitingAsync(int searches)
    {
        for (var i = 0; i < 100 && app.Searches.Waiting != searches; i++)
        {
            await Task.Delay(100, Ct);
        }

        Assert.Equal(searches, app.Searches.Waiting);
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public async Task A_search_that_fails_in_any_other_way_keeps_the_games_the_count_and_Try_again(int width, int height, bool byLink)
    {
        var word = Word();
        await GameAsync($"{word} of the club", inClub: true);
        await GameAsync($"A {word} only on BGG");
        var page = await HostGamesAsync(width, height, byLink);
        app.Bgg.Breaks = () => new InvalidOperationException("Something else went wrong (test).");
        try
        {
            await SearchAsync(page, word);
            await Assertions.Expect(Line(page)).ToContainTextAsync("1 of 1 game found. BoardGameGeek didn't answer.");
            await Assertions.Expect(Names(page)).ToHaveTextAsync([$"{word} of the club"]);

            app.Bgg.Breaks = null;
            await Line(page).GetByRole(AriaRole.Button, new() { Name = "Try again" }).ClickAsync();
            await SaysAsync(page, "2 of 2 games found.");
        }
        finally
        {
            app.Bgg.Breaks = null;
        }
    }

    [Fact]
    public async Task A_link_to_an_expansion_says_why_it_cannot_be_offered()
    {
        app.Bgg.Games[699_999] = new GameReferenceData(699_999, "Zebra: More stripes", null, 2, 4, null, 0, 0m, 0m, AddOn: true);
        var page = await HostGamesAsync(375, 812, byLink: false);

        await SearchAsync(page, "https://boardgamegeek.com/boardgameexpansion/699999/zebra-more-stripes");

        await Assertions.Expect(Line(page).GetByRole(AriaRole.Alert)).ToHaveTextAsync(
            "That link is for an expansion or accessory, so it can't be offered as a game. Offer the main game, then add the expansion to it.");
        await Assertions.Expect(Names(page)).ToHaveCountAsync(0);
        await ShotAsync(page, "expansion-link-375");
    }
}
