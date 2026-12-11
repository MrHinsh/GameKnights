using System.Text.Json;
using GameKnights.GameNights.Contracts;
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
public sealed class StatsApp : IAsyncLifetime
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
            .UseSetting("Seed:SheetFile", Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json")));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        var ct = TestContext.Current.CancellationToken;

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            OrganiserId = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            Organiser = (await sp.GetRequiredService<IPeopleQueries>().GetManyAsync([OrganiserId], ct))[OrganiserId].DisplayName;
            var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(ct))!;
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

        // The scenario's history has no ballots, so this night is the year's only one with votes.
        Assert.True(seated > 0);
        Assert.Equal(new PickShares(seated, first, second, third, none), app.After.Picks);
        Assert.Equal(PickShares.Empty, app.Before.Picks);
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
        foreach (var heading in new[] { "Most played", "Most wanted", "Most nominated", "Hidden gems", "New to the club", "Got their pick", "Attendance per night", "Weight trend", "Top hosts", "Play streaks" })
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
        }

        await Assertions.Expect(page.Locator("section[aria-labelledby=st-th] li")).ToHaveCountAsync(Math.Min(5, app.After.TopHosts.Count));
        await Assertions.Expect(page.Locator(".st-note")).ToContainTextAsync("Not possible yet");
        await Assertions.Expect(page.Locator(".st-note li")).ToHaveCountAsync(6);
        await MyPagesTests.NoSideScrollAsync(page);
        if (phone)
        {
            // Board 34b: the cards stack in one column and the numbers sit two by two.
            var cards = await page.Locator(".st-grid2").First.Locator("> section").EvaluateAllAsync<double[]>("els => els.map(e => e.getBoundingClientRect().left)");
            Assert.Equal(cards[0], cards[1]);
            var tiles = await nums.EvaluateAllAsync<double[]>("els => els.map(e => e.getBoundingClientRect().top)");
            Assert.Equal(tiles[0], tiles[1]);
            Assert.NotEqual(tiles[1], tiles[2]);
        }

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
        foreach (var heading in new[] { "My games", "Did I get my pick?", "My nominations", "Hosted and taught", "Played with most", "New to me", "My wish list" })
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
        }

        await Assertions.Expect(page.GetByText("Only you see this list.")).ToBeVisibleAsync();
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, phone ? "stats-me-375.png" : "stats-me-1280.png");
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
