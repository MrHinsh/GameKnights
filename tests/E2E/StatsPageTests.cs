using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.Library.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Stats.Application;
using GameKnights.Stats.Contracts;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using ModelContextProtocol.Client;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The scenario club (tests/assets/senario-democracy-01.json, as the sheet seed brings it in) for Stats (boards 34,
/// 34b; T249). The stats are first computed from the seeded history; then this week's night has its tables built and
/// published, the outbox is delivered (which marks its year out of date) and the stale periods are recomputed, as the
/// stats worker does in the background.
/// </summary>
public sealed class StatsApp : IAsyncLifetime, ISharedBrowser
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-stats-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public string BaseUrl { get; private set; } = "";
    public PersonId OrganiserId { get; private set; }
    public string Organiser { get; private set; } = "";
    public GameNightId Published { get; private set; }
    public string Year { get; private set; } = "";
    public ClubStatsView Before { get; private set; } = null!;
    public IReadOnlyList<string> StaleAfterPublish { get; private set; } = [];
    public ClubStatsView After { get; private set; } = null!;
    /// <summary>The organiser's My collection for the year (T253): they own every game published this week and one never run.</summary>
    public MyCollectionStatsView Collection { get; private set; } = null!;
    public IReadOnlyList<string> OwnedPlayed { get; private set; } = [];
    public const string ShelfOnly = "Shelf Only Game";
    /// <summary>The club's day: its history runs to 2026, so the week's night has to be in 2026 too, whatever day the tests run.</summary>
    private static readonly DateTimeOffset Starts = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A clock that starts at a set moment and runs on from there.</summary>
    private sealed class ClockFrom(DateTimeOffset start) : TimeProvider
    {
        private readonly long _started = System.GetTimestamp();

        public override DateTimeOffset GetUtcNow() => start + System.GetElapsedTime(_started);
    }

    /// <summary>Counts what the pages ask the API for.</summary>
    public HeldAnswers Answers { get; } = new();
    public IServiceProvider Services => _factory.Services;
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Bgg:UseRecordedStub", "true")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json"))
            .ConfigureTestServices(s => s.AddSingleton<IStartupFilter>(Answers).AddSingleton<TimeProvider>(new ClockFrom(Starts))));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        var ct = TestContext.Current.CancellationToken;

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            OrganiserId = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            Organiser = (await sp.GetRequiredService<IPeopleQueries>().GetManyAsync([OrganiserId], ct))[OrganiserId].DisplayName;
            var night = await ScenarioNight.GetAsync(sp, ct);
            Published = night.Id;
            Year = StatsPeriod.Of(night.Date.Year);

            // Nothing computed yet: the first run computes every period.
            Assert.True(await sp.GetRequiredService<IRecomputeStats>().RecomputeStaleAsync(ct) > 0);
            Before = await sp.GetRequiredService<IStatsQueries>().GetClubAsync(Year, ct);
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var arrange = sp.GetRequiredService<IArrangeSeating>();
            Assert.True((await arrange.BuildAsync(Published, "Borda", null, OrganiserId, ct)).IsSuccess);
            Assert.True((await arrange.PublishAsync(Published, OrganiserId, ct)).IsSuccess);
        }

        await _factory.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(ct);
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            StaleAfterPublish = [.. (await sp.GetRequiredService<IStatsStore>().GetStaleAsync(ct)).Select(s => s.Period)];
            await Task.Delay(20, ct);
            Assert.True(await sp.GetRequiredService<IRecomputeStats>().RecomputeStaleAsync(ct) > 0);
            After = await sp.GetRequiredService<IStatsQueries>().GetClubAsync(Year, ct);
        }

        // The organiser links a BGG collection (as the collection sync would store it): this week's games and one never run.
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var tables = (await sp.GetRequiredService<ISeatingQueries>().GetPublishedAsync(Published, ct))!;
            var games = await sp.GetRequiredService<IGameQueries>().GetManyAsync(tables.Select(t => t.GameId).Distinct(), ct);
            var items = games.Values.Where(g => g.BggId is not null).Select(g => new CollectionItem(g.BggId!.Value, g.Name, true, false))
                .Append(new CollectionItem(999_991, ShelfOnly, true, false)).ToList();
            OwnedPlayed = [.. games.Values.Where(g => g.BggId is not null).Select(g => g.Name)];
            var repo = sp.GetRequiredService<IMemberCollectionRepository>();
            var now = sp.GetRequiredService<TimeProvider>().GetUtcNow();
            var mine = MemberCollection.Start(OrganiserId, "stats-tester", now);
            mine.Merge(items, now);
            repo.Add(mine);
            await repo.SaveAsync(ct);
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            // Nothing marked out of date: only the collection read makes the worker recompute the My collection stats.
            Assert.Empty(await sp.GetRequiredService<IStatsStore>().GetStaleAsync(ct));
            await sp.GetRequiredService<IRecomputeStats>().RecomputeStaleAsync(ct);
            Collection = await sp.GetRequiredService<IStatsQueries>().GetMyCollectionAsync(OrganiserId, Year, ct);
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
    }

    /// <summary>An MCP client signed in as the organiser.</summary>
    public async Task<McpClient> ConnectAsync()
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(BaseUrl + "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + DevelopmentToken.For(OrganiserId) },
        });
        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await Browser.DisposeAsync();
        Playwright.Dispose();
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class StatsAppCollection : ICollectionFixture<StatsApp>
{
    public const string Name = "stats-app";
}

/// <summary>Stats (boards 34 and 34b, T249): stored stats, recomputed after a publish, on the page at 1280×900 and 375×812, and over MCP.</summary>
[Collection(StatsAppCollection.Name)]
public class StatsPageTests(StatsApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void On_the_scenario_seed_the_2026_stats_are_not_zero()
    {
        var c = app.Before;
        Assert.Equal("2026", app.Year);
        Assert.True(c.Ready);
        Assert.Contains(2026, c.Years);
        Assert.Contains(2025, c.Years);
        Assert.True(c.Nights > 0 && c.Plays > 0 && c.UniqueGames > 0 && c.TablesPerNight > 0, $"{c.Nights} nights, {c.Plays} plays");
        Assert.NotEmpty(c.MostPlayed);
        Assert.NotEmpty(c.TopHosts);
        Assert.True(c.TopHosts.Count <= 5);
        Assert.NotEmpty(c.Attendance);
        Assert.Contains(c.WeightByMonth, m => m.Weight > 0);
        Assert.True(c.NewGamesCount > 0);
    }

    [Fact]
    public void Publishing_marks_its_year_out_of_date_and_the_recompute_counts_the_new_tables()
    {
        Assert.Contains(app.Year, app.StaleAfterPublish);
        Assert.Contains(StatsPeriod.AllTime, app.StaleAfterPublish);
        Assert.Equal(app.Before.Nights + 1, app.After.Nights);
        Assert.True(app.After.Plays > app.Before.Plays);
        Assert.True(app.After.UpdatedAt > app.Before.UpdatedAt);
    }

    [Fact]
    public async Task A_new_build_of_the_stats_code_recomputes_every_period_once()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var recompute = sp.GetRequiredService<IRecomputeStats>();
        await recompute.RecomputeStaleAsync(Ct);

        // Stats stored by an older build: the next run recomputes every period, then nothing until something changes.
        await sp.GetRequiredService<IStatsStore>().SetCodeVersionAsync("an older build", Ct);
        Assert.True(await recompute.RecomputeStaleAsync(Ct) >= 3, "every year and all time");
        Assert.Equal(0, await recompute.RecomputeStaleAsync(Ct));
    }

    [Fact]
    public async Task Got_their_pick_matches_the_published_nights_ballots_and_seats()
    {
        int seated = 0, first = 0, second = 0, third = 0, none = 0;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var tables = (await sp.GetRequiredService<ISeatingQueries>().GetPublishedAsync(app.Published, Ct))!;
            foreach (var b in (await sp.GetRequiredService<ISelectionQueries>().GetBallotsAsync(app.Published, Ct)).Where(b => !b.IsDefault && b.Ranks.Count > 0))
            {
                if (tables.FirstOrDefault(t => t.Host == b.PersonId || t.Seats.Contains(b.PersonId)) is not { } table)
                {
                    continue;
                }

                seated++;
                _ = b.Ranks.Take(3).ToList().IndexOf(table.GameId) switch { 0 => first++, 1 => second++, 2 => third++, _ => none++ };
            }
        }

        // The scenario's past nights carry their ballots too, so publishing this night adds its picks to theirs.
        Assert.True(seated > 0);
        var b4 = app.Before.Picks;
        Assert.Equal(new PickShares(b4.Seated + seated, b4.First + first, b4.Second + second, b4.Third + third, b4.None + none), app.After.Picks);
    }

    [Fact]
    public async Task The_year_filter_gives_each_year_and_all_time()
    {
        using var scope = app.Services.CreateScope();
        var stats = scope.ServiceProvider.GetRequiredService<IStatsQueries>();
        var y2025 = await stats.GetClubAsync("2025", Ct);
        var all = await stats.GetClubAsync(StatsPeriod.AllTime, Ct);
        Assert.Equal("2025", y2025.Period);
        Assert.True(y2025.Nights > 0);
        Assert.Equal(y2025.Nights + app.After.Nights, all.Nights);
        Assert.Equal(y2025.Plays + app.After.Plays, all.Plays);
        Assert.All(y2025.Attendance, a => Assert.Equal(2025, a.Date.Year));
        // No year asked for: the newest year with stats.
        Assert.Equal("2026", (await stats.GetClubAsync(null, Ct)).Period);
    }

    [Fact]
    public async Task The_API_and_MCP_give_the_same_stats_and_Me_is_the_callers_own()
    {
        await using var mcp = await app.ConnectAsync();
        var club = await mcp.CallToolAsync("get_club_stats", new Dictionary<string, object?> { ["year"] = "2026" }, cancellationToken: Ct);
        Assert.NotEqual(true, club.IsError);
        var clubView = JsonSerializer.Deserialize<ClubStatsView>(Text(club), Web)!;
        Assert.Equal((app.After.Nights, app.After.Plays, app.After.UniqueGames), (clubView.Nights, clubView.Plays, clubView.UniqueGames));

        var mine = await mcp.CallToolAsync("get_my_stats", new Dictionary<string, object?> { ["year"] = "all" }, cancellationToken: Ct);
        Assert.NotEqual(true, mine.IsError);
        var me = JsonSerializer.Deserialize<MyStatsView>(Text(mine), Web)!;
        using var scope = app.Services.CreateScope();
        var expected = await scope.ServiceProvider.GetRequiredService<IStatsQueries>().GetMineAsync(app.OrganiserId, StatsPeriod.AllTime, Ct);
        Assert.Equal((expected.NightsAttended, expected.GamesPlayed, expected.Hosted), (me.NightsAttended, me.GamesPlayed, me.Hosted));
        Assert.Equal(expected.PlayedWith.Select(p => p.Name), me.PlayedWith.Select(p => p.Name));

        var bad = await mcp.CallToolAsync("get_club_stats", new Dictionary<string, object?> { ["year"] = "last year" }, cancellationToken: Ct);
        Assert.True(bad.IsError);
    }

    [Fact]
    public async Task Your_weight_is_stored_with_my_stats_and_the_API_and_MCP_give_it()
    {
        using var scope = app.Services.CreateScope();
        var expected = (await scope.ServiceProvider.GetRequiredService<IStatsQueries>().GetMineAsync(app.OrganiserId, app.Year, Ct)).Weight!;
        Assert.NotNull(expected.You);
        Assert.NotNull(expected.Club);
        Assert.InRange(expected.HeavierThanPct, 0, 100);
        Assert.NotEmpty(expected.Months);
        Assert.All(expected.Months, m => Assert.Equal(2026, m.Year));

        await using var mcp = await app.ConnectAsync();
        var mine = await mcp.CallToolAsync("get_my_stats", new Dictionary<string, object?> { ["year"] = app.Year }, cancellationToken: Ct);
        var w = JsonSerializer.Deserialize<MyStatsView>(Text(mine), Web)!.Weight!;
        Assert.Equal((expected.You, expected.Club, expected.HeavierThanPct, expected.Months.Count), (w.You, w.Club, w.HeavierThanPct, w.Months.Count));
    }

    [Fact]
    public async Task My_collection_is_recomputed_when_a_collection_is_read_and_the_API_and_MCP_give_it_to_its_member_only()
    {
        var k = app.Collection;
        Assert.True(k.Ready);
        Assert.False(k.NoBggUsername);
        Assert.All(k.Played, p => Assert.Contains(p.Name, app.OwnedPlayed));
        Assert.Equal(Math.Min(5, app.OwnedPlayed.Distinct().Count()), k.Played.Count);
        Assert.Contains(k.NeverPlayed, n => n.Name == StatsApp.ShelfOnly);
        Assert.NotNull(k.BringNext);

        await using var mcp = await app.ConnectAsync();
        var r = await mcp.CallToolAsync("get_my_collection_stats", new Dictionary<string, object?> { ["year"] = app.Year }, cancellationToken: Ct);
        Assert.NotEqual(true, r.IsError);
        var view = JsonSerializer.Deserialize<MyCollectionStatsView>(Text(r), Web)!;
        Assert.Equal(k.Played.Select(p => p.Name), view.Played.Select(p => p.Name));
        Assert.Equal(k.NeverPlayed.Select(p => p.Name), view.NeverPlayed.Select(p => p.Name));

        // Someone with no BGG username sees the empty state.
        using var scope = app.Services.CreateScope();
        var other = new PersonId(Guid.NewGuid());
        Assert.True((await scope.ServiceProvider.GetRequiredService<IStatsQueries>().GetMyCollectionAsync(other, app.Year, Ct)).NoBggUsername);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_My_collection_tab_shows_what_I_own_by_play_demand_and_never_played(bool phone)
    {
        var page = await SignInAsync("/stats?tab=col", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Tab, new() { Name = "My collection" })).ToHaveAttributeAsync("aria-selected", "true");
        await Assertions.Expect(page.GetByText($"Signed in as {app.Organiser}. Only you see this tab.")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".st-tipbox")).ToContainTextAsync("Bring next:");
        foreach (var heading in new[] { "Played from your collection", "In demand", "On your shelf, never played here" })
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
        }

        await Assertions.Expect(page.Locator("section[aria-labelledby=st-cpl] li")).ToHaveCountAsync(app.Collection.Played.Count);
        await Assertions.Expect(page.Locator("section[aria-labelledby=st-cnp]")).ToContainTextAsync(StatsApp.ShelfOnly);
        if (app.Collection.InDemand.Count > 0)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Offer it next week" }).First).ToHaveAttributeAsync("href", "/host-call");
        }

        await Assertions.Expect(page.GetByText("\"played\" means the game was run, not necessarily your copy")).ToBeVisibleAsync();
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, phone ? "stats-collection-375.png" : "stats-collection-1280.png");

        // The year selector applies here too.
        await page.GetByLabel("Year").SelectOptionAsync("all");
        await Assertions.Expect(page.GetByText("Games you own, by tables run at the club all time.")).ToBeVisibleAsync();
    }

    private static string Text(ModelContextProtocol.Protocol.CallToolResult r) =>
        string.Join("", r.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(c => c.Text));

    private async Task<IPage> SignInAsync(string path, bool phone)
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = app.Organiser, Exact = true }).First.ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        return page;
    }

    /// <summary>Weight trend on the board's phone frame (the 360px frame for single letters) beside the build, as Stats-weight-{width}.png.</summary>
    private static string StatsBoard([System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "design-canvas")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir!.FullName, "docs", "design-canvas", "stats", "core", "Stats.dc.html");
    }

    private async Task WeightTrendBesideBoardAsync(int width, bool letters, string folder)
    {
        var file = StatsBoard();
        var board = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1500, Height = 1000 } })).NewPageAsync();
        await board.GotoAsync(new Uri(file).AbsoluteUri);
        var frames = board.Locator(".gk-phone").Filter(new() { Has = board.Locator("[aria-label='Average weight by month']") });
        var frame = letters ? board.Locator(".gk-phone[style*='360px']") : frames.First;
        var boardCard = frame.Locator("[aria-label='Average weight by month']").Locator("xpath=ancestor::*[contains(@class,'gk-card')][1]");
        await boardCard.EvaluateAsync("e => { if (e.tagName === 'DETAILS') e.open = true; }");

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 812 }, IsMobile = true, HasTouch = true })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/stats");
        await page.GetByRole(AriaRole.Button, new() { Name = app.Organiser, Exact = true }).First.ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var months = page.GetByRole(AriaRole.Img, new() { Name = "Average weight by month" });
        await months.ScrollIntoViewIfNeededAsync();
        var past = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('body *')].filter(e => { const r = e.getBoundingClientRect(); return r.width > 0 && r.right > document.documentElement.clientWidth + 0.5; }).map(e => e.tagName + '.' + e.className)");
        Assert.True(past.Length == 0, $"Stats {width}: past the right edge: {string.Join(", ", past)}");
        var buildCard = months.Locator("xpath=ancestor::*[self::section or self::article][1]");

        var left = Convert.ToBase64String(await boardCard.ScreenshotAsync());
        var right = Convert.ToBase64String(await buildCard.ScreenshotAsync());
        var side = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 900, Height = 400 } })).NewPageAsync();
        await side.SetContentAsync($"<body style=\"margin:0;font:600 14px sans-serif;display:flex;gap:20px;padding:10px;align-items:flex-start\"><figure style=\"margin:0\"><figcaption>Board{(letters ? " (360 frame)" : "")}</figcaption><img src=\"data:image/png;base64,{left}\"></figure><figure style=\"margin:0\"><figcaption>Build {width}</figcaption><img src=\"data:image/png;base64,{right}\"></figure></body>");
        Directory.CreateDirectory(folder);
        await side.ScreenshotAsync(new() { Path = Path.Combine(folder, $"Stats-weight-{width}.png"), FullPage = true });
        await side.Context.CloseAsync();
        await board.Context.CloseAsync();
        await page.Context.CloseAsync();
    }

    /// <summary>The approved Weight trend labels: single letters on a 320px phone, three-letter months from 375px.</summary>
    [Theory]
    [InlineData(320, true)]
    [InlineData(375, false)]
    [InlineData(390, false)]
    public async Task The_weight_trend_shows_a_bar_for_each_month_with_nights_and_its_name_fits(int width, bool letters)
    {
        if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is { Length: > 0 } folder && width != 375)
        {
            await WeightTrendBesideBoardAsync(width, letters, folder);
        }

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 812 }, IsMobile = true, HasTouch = true })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/stats");
        await page.GetByRole(AriaRole.Button, new() { Name = app.Organiser, Exact = true }).First.ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var months = page.GetByRole(AriaRole.Img, new() { Name = "Average weight by month" });
        await Assertions.Expect(months).ToBeVisibleAsync();

        // One bar per month that had nights (designer, 2026-12-18), each named in three letters that fit its column.
        // Three letters where they fit; a single letter on a narrow phone (360 px and under).
        var labels = months.Locator(letters ? ".st-m-short" : ".st-m-long");
        var names = await labels.AllTextContentsAsync();
        Assert.InRange(names.Count, 1, 12);
        Assert.All(names, n => Assert.Matches(letters ? "^[JFMASOND]$" : "^(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)$", n));
        await Assertions.Expect(labels.First).ToBeVisibleAsync();
        var clipped = await labels.EvaluateAllAsync<int>("ls => ls.filter(l => l.scrollWidth > l.clientWidth + 1 || l.getBoundingClientRect().right > document.documentElement.clientWidth).length");
        Assert.Equal(0, clipped);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_page_shows_the_club_and_my_stats_by_year_with_the_not_possible_yet_note(bool phone)
    {
        var page = await SignInAsync("/stats", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Stats", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel("Year")).ToHaveValueAsync("2026");
        await Assertions.Expect(page.Locator(".st-updated")).ToContainTextAsync("Updated ");
        var nums = page.Locator(".st-num strong");
        await Assertions.Expect(nums.First).ToHaveTextAsync(app.After.Nights.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Assertions.Expect(nums.Nth(1)).ToHaveTextAsync(app.After.Plays.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var heading in new[] { "Most played", "Most wanted", "Most nominated", "Hidden gems", "New to the club", "Got their pick", $"Attendance per night · {app.Year}", "Weight trend", "Top hosts", "Play streaks" })
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
        }

        await Assertions.Expect(page.Locator("section[aria-labelledby=st-th] li")).ToHaveCountAsync(Math.Min(5, app.After.TopHosts.Count));
        await Assertions.Expect(page.Locator(".st-note")).ToContainTextAsync("Not possible yet");
        await Assertions.Expect(page.Locator(".st-note li")).ToHaveCountAsync(6);
        await MyPagesTests.NoSideScrollAsync(page);
        if (phone)
        {
            // R19: the tabs come straight after the title, then the year, with no gap left by the title or the hidden panels.
            var order = await page.EvaluateAsync<double[]>("() => ['.st-title', '.st-tabs', '.st-year'].map(s => document.querySelector(s).getBoundingClientRect()).flatMap(r => [r.top, r.bottom])");
            Assert.True(order[2] - order[1] < 48, $"The tabs start {order[2] - order[1]:0}px below the title.");
            Assert.True(order[4] >= order[3], "The year comes after the tabs.");
            // Board 34b: the cards stack in one column and the numbers sit two by two.
            var cards = await page.Locator(".st-grid2").First.Locator("> section").EvaluateAllAsync<double[]>("els => els.map(e => e.getBoundingClientRect().left)");
            Assert.Equal(cards[0], cards[1]);
            // Measured once the tiles have settled (web fonts can still be swapping in).
            var tiles = await nums.EvaluateAllAsync<double[]>("els => els.map(e => e.getBoundingClientRect().top)");
            for (var i = 0; i < 20 && tiles[0] != tiles[1]; i++)
            {
                await Task.Delay(100, Ct);
                tiles = await nums.EvaluateAllAsync<double[]>("els => els.map(e => e.getBoundingClientRect().top)");
            }

            Assert.Equal(tiles[0], tiles[1]);
            Assert.NotEqual(tiles[1], tiles[2]);
        }

        // Attendance (board 34): a 0, 30, 60 axis and no x-axis; each bar gives its date and count on hover, tap or focus.
        await Assertions.Expect(page.Locator(".st-yax span")).ToHaveTextAsync(["60", "30", "0"]);
        var bar = page.Locator(".st-cols.scaled > div").First;
        var first = app.After.Attendance[0];
        var tip = $"{first.Date.ToString("ddd d MMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"))} · {first.People} people";
        await Assertions.Expect(bar).ToHaveAttributeAsync("tabindex", "0");
        await Assertions.Expect(bar).ToHaveAttributeAsync("aria-label", tip);
        await bar.FocusAsync();
        await Assertions.Expect(bar.Locator(".st-tip")).ToBeVisibleAsync();
        await Assertions.Expect(bar.Locator(".st-tip")).ToHaveTextAsync(tip);
        await Assertions.Expect(page.GetByText("check-in is not built yet")).ToHaveCountAsync(0);

        await MyPagesTests.Shot(page, phone ? "stats-club-375.png" : "stats-club-1280.png");

        // The year filter.
        await page.GetByLabel("Year").SelectOptionAsync("2025");
        await Assertions.Expect(page.GetByText("Tables run, in 2025.")).ToBeVisibleAsync();
        await page.GetByLabel("Year").SelectOptionAsync("all");
        await Assertions.Expect(page.GetByText("Tables run, all time.")).ToBeVisibleAsync();

        // Me: only the signed-in member's own.
        await page.GetByRole(AriaRole.Tab, new() { Name = "Me" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Tab, new() { Name = "Me" })).ToHaveAttributeAsync("aria-selected", "true");
        await Assertions.Expect(page.GetByText($"Signed in as {app.Organiser}. Only you see this tab.")).ToBeVisibleAsync();
        foreach (var heading in new[] { "My games", "Did I get my pick?", "My nominations", "Hosted", "Played with most", "New to me", "My wish list" })
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
        }

        await Assertions.Expect(page.GetByText("Only you see this list.")).ToBeVisibleAsync();
        // Your weight, for the year chosen (all time here).
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your weight · All time", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".st-big")).ToContainTextAsync("You play heavier than ");
        await Assertions.Expect(page.Locator(".st-mk")).ToHaveCountAsync(2);
        await Assertions.Expect(page.Locator(".st-spark polyline")).ToBeAttachedAsync();
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, phone ? "stats-me-375.png" : "stats-me-1280.png");
    }

    [Fact]
    public async Task A_tab_is_loaded_when_it_is_first_chosen_and_again_only_for_another_year()
    {
        const string Club = "/api/stats/club", Mine = "/api/stats/me", Collection = "/api/stats/my-collection";
        (int Club, int Mine, int Collection) Asked() => (app.Answers.Asked(Club), app.Answers.Asked(Mine), app.Answers.Asked(Collection));
        async Task Choose(IPage on, string tab)
        {
            await on.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }).ClickAsync();
            await Assertions.Expect(on.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true })).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(on.GetByRole(AriaRole.Tabpanel, new() { Name = tab, Exact = true })).ToBeVisibleAsync();
        }

        var before = Asked();
        var page = await SignInAsync("/stats", phone: true);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByText($"Tables run, in {app.Year}.")).ToBeVisibleAsync();
        var opened = Asked();
        Assert.True(opened.Club > before.Club);
        Assert.Equal((before.Mine, before.Collection), (opened.Mine, opened.Collection));

        await Choose(page, "Me");
        await Assertions.Expect(page.GetByText($"Signed in as {app.Organiser}. Only you see this tab.")).ToBeVisibleAsync();
        await Choose(page, "My collection");
        await Choose(page, "Club");
        await Choose(page, "Me");
        Assert.Equal((opened.Club, opened.Mine + 1, opened.Collection + 1), Asked());

        // Another year loads the club's stats and the tab shown, for that year.
        await page.GetByLabel("Year").SelectOptionAsync("all");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your weight · All time", Exact = true })).ToBeVisibleAsync();
        Assert.Equal((opened.Club + 1, opened.Mine + 2, opened.Collection + 1), Asked());
    }

    /// <summary>#45: a tab whose stats are slow is chosen at once and says it is loading; the one before it never looks like it.</summary>
    [Theory]
    [InlineData("Me", "/api/stats/me")]
    [InlineData("My collection", "/api/stats/my-collection")]
    public async Task A_tab_is_chosen_at_once_while_its_stats_load(string tab, string path)
    {
        var page = await SignInAsync("/stats", phone: true);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var club = page.GetByRole(AriaRole.Tabpanel, new() { Name = "Club", Exact = true });
        await Assertions.Expect(club).ToBeVisibleAsync();

        var held = app.Answers.Next(path);
        await page.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }).ClickAsync();
        await held.WorkedOut;
        await Assertions.Expect(page.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true })).ToHaveAttributeAsync("aria-selected", "true");
        await Assertions.Expect(page.Locator(".st-page").GetByText("Loading…", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(club).ToHaveCountAsync(0);

        held.Deliver();
        await Assertions.Expect(page.GetByRole(AriaRole.Tabpanel, new() { Name = tab, Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".st-page").GetByText("Loading…", new() { Exact = true })).ToHaveCountAsync(0);

        // A tab that could not be read says why, and says it is loading when it is tried again.
        await page.GetByLabel("Year").SelectOptionAsync("all");
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("for all time.");
        await page.GetByRole(AriaRole.Tab, new() { Name = "Club", Exact = true }).ClickAsync();
        await page.GetByLabel("Year").SelectOptionAsync("2025");
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("for 2025.");
        app.Answers.RefuseNext(path, "Busy just now.");
        await page.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Busy just now.");
        held = app.Answers.Next(path);
        await page.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }).ClickAsync();
        await held.WorkedOut;
        await Assertions.Expect(page.Locator(".st-page").GetByText("Loading…", new() { Exact = true })).ToBeVisibleAsync();
        held.Deliver();
        await Assertions.Expect(page.GetByRole(AriaRole.Tabpanel, new() { Name = tab, Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>#45: of two tabs chosen one after the other, the later stays, whichever stats arrive last.</summary>
    [Fact]
    public async Task A_late_tab_never_takes_the_place_of_the_one_chosen_after_it()
    {
        var page = await SignInAsync("/stats", phone: true);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var first = app.Answers.Next("/api/stats/me");
        await page.GetByRole(AriaRole.Tab, new() { Name = "Me", Exact = true }).ClickAsync();
        await first.WorkedOut;

        await page.GetByRole(AriaRole.Tab, new() { Name = "My collection", Exact = true }).ClickAsync();
        var shown = page.GetByRole(AriaRole.Tabpanel, new() { Name = "My collection", Exact = true });
        await Assertions.Expect(shown).ToBeVisibleAsync();

        first.Deliver();
        await page.WaitForTimeoutAsync(1000);
        await Assertions.Expect(shown).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Tab, new() { Name = "My collection", Exact = true })).ToHaveAttributeAsync("aria-selected", "true");
        await Assertions.Expect(page.GetByRole(AriaRole.Tabpanel, new() { Name = "Me", Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Past_nights_fills_its_first_page_from_the_call_that_gives_its_years()
    {
        const string Path = "/api/past-nights";
        var before = app.Answers.Asked(Path);
        var page = await SignInAsync("/past-nights", phone: true);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "2025", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".compact-list-count")).ToContainTextAsync("Showing ");

        // Once for the page as first sent, and once when it goes live.
        Assert.Equal(2, app.Answers.Asked(Path) - before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stats_is_a_header_link_on_a_wide_screen_and_under_Me_on_a_phone(bool phone)
    {
        var page = await SignInAsync("/past-nights", phone);
        if (phone)
        {
            // On a phone Me is in the bottom tabs.
            await page.GetByRole(AriaRole.Navigation, new() { Name = "Tabs" }).GetByRole(AriaRole.Button, new() { Name = "Me" }).TapAsync();
            await page.Locator("#me-menu").GetByRole(AriaRole.Link, new() { Name = "Stats" }).ClickAsync();
        }
        else
        {
            await page.Locator("header").GetByRole(AriaRole.Link, new() { Name = "Stats", Exact = true }).ClickAsync();
        }

        await page.WaitForURLAsync(app.BaseUrl + "/stats");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Stats", Level = 1 })).ToBeVisibleAsync();
    }
}
