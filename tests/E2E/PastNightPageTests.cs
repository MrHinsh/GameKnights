using System.Text.RegularExpressions;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using ModelContextProtocol.Client;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The scenario club (tests/assets/senario-democracy-01.json, as the sheet seed brings it in) on a real port with a
/// browser, for Past nights (board 20 v2) and a past night opened (boards 33, 33b). This week's night, its tables
/// published, is moved back to 2 December 2026, so some of its offered games show "No table"; 23 November 2026 is cancelled.
/// </summary>
public sealed class ScenarioApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-pastnight-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public static readonly DateOnly Extra = new(2026, 12, 2);
    public static readonly DateOnly Cancelled = new(2026, 11, 23);

    public string BaseUrl { get; private set; } = "";
    public string Organiser { get; private set; } = "";
    public string NoTableGame { get; private set; } = "";
    public string NoTableHost { get; private set; } = "";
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

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ct = TestContext.Current.CancellationToken;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            Organiser = (await sp.GetRequiredService<IPeopleQueries>().GetManyAsync([organiser], ct))[organiser].DisplayName;

            // This week's night, with its nominations, gets its tables built and published, then moves back to
            // 2 December: some of its offered games got no table.
            var night = (await ScenarioNight.GetAsync(sp, ct)).Id;
            var arrange = sp.GetRequiredService<IArrangeSeating>();
            Assert.True((await arrange.BuildAsync(night, "Borda", null, organiser, ct)).IsSuccess);
            Assert.True((await arrange.PublishAsync(night, organiser, ct)).IsSuccess);
            var ran = (await sp.GetRequiredService<ISeatingQueries>().GetPublishedAsync(night, ct))!.Select(t => (t.GameId, t.Host)).ToHashSet();
            var offered = await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, ct);
            var (game, host) = offered.SelectMany(o => o.Hosts.Select(h => (o.GameId, h.Host))).First(o => !ran.Contains(o));
            NoTableGame = (await sp.GetRequiredService<IGameQueries>().GetManyAsync([game], ct))[game].Name;
            NoTableHost = (await sp.GetRequiredService<IPeopleQueries>().GetManyAsync([host], ct))[host].DisplayName;
            var db = sp.GetRequiredService<GameKnights.GameNights.Data.GameNightsDbContext>();
            var id = night.Value.ToString().ToUpperInvariant();
            Assert.Equal(1, await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlAsync(db.Database,
                $"UPDATE gamenights_GameNight SET Date = {Extra.ToString("yyyy-MM-dd")} WHERE upper(Id) = {id}", ct));
            var cancelled = Cancelled.ToString("yyyy-MM-dd");
            Assert.Equal(1, await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlAsync(db.Database,
                $"UPDATE gamenights_GameNight SET Status = 'Cancelled' WHERE Date = {cancelled}", ct));
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
    }

    /// <summary>An MCP client signed in as the organiser.</summary>
    public async Task<McpClient> ConnectAsync()
    {
        using var scope = Services.CreateScope();
        var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(default))[0];
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(BaseUrl + "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + DevelopmentToken.For(organiser) },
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
public sealed class ScenarioAppCollection : ICollectionFixture<ScenarioApp>
{
    public const string Name = "scenario-app";
}

/// <summary>Past nights (board 20 v2) and a past night opened (boards 33, 33b), at 1280×900 and 375×812.</summary>
[Collection(ScenarioAppCollection.Name)]
public class PastNightPageTests(ScenarioApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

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
    public async Task The_list_searches_by_game_host_or_player_filters_by_year_pages_older_nights_and_a_row_opens_the_night(bool phone)
    {
        var page = await SignInAsync("/past-nights", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var rows = page.Locator("ul.pn-rows > li");
        await Assertions.Expect(rows).ToHaveCountAsync(10);
        // Newest first; every date shows its year.
        await Assertions.Expect(rows.First).ToContainTextAsync("Monday 7 December 2026");
        await Assertions.Expect(rows.Nth(1)).ToContainTextAsync("Wednesday 2 December 2026");
        var nov30 = page.Locator("a.pn-row", new() { HasText = "Monday 30 November 2026" });
        await Assertions.Expect(nov30).ToContainTextAsync("10 tables · 42 people");
        await Assertions.Expect(page.Locator(".pn-row", new() { HasText = "Monday 23 November 2026" })).ToContainTextAsync("Cancelled");
        await MyPagesTests.NoSideScrollAsync(page);
        await MyPagesTests.Shot(page, phone ? "past-nights-375.png" : "past-nights-1280.png");

        // Older nights adds the next ten below.
        await page.GetByRole(AriaRole.Button, new() { Name = "Older nights" }).ClickAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(20);

        // A year.
        await page.GetByLabel("Year").SelectOptionAsync("2025");
        await Assertions.Expect(rows.First).ToContainTextAsync("2025");
        Assert.All(await rows.AllInnerTextsAsync(), t => Assert.Contains(" 2025", t, StringComparison.Ordinal));
        await page.GetByLabel("Year").SelectOptionAsync("");

        // A game, a host by full name, and a player.
        foreach (var term in new[] { "Vantage", "Willow Carter", "Oscar Reid" })
        {
            await page.GetByLabel("Game, host or player").FillAsync(term);
            await page.GetByLabel("Game, host or player").PressAsync("Enter");
            await Assertions.Expect(page.Locator(".hi-filter .me-hint")).ToContainTextAsync($"with “{term}”");
            await Assertions.Expect(nov30).ToBeVisibleAsync();
        }

        await page.GetByLabel("Game, host or player").FillAsync("No such game anywhere");
        await page.GetByLabel("Game, host or player").PressAsync("Enter");
        await Assertions.Expect(page.GetByText("No past nights match.")).ToBeVisibleAsync();
        await page.Locator(".hi-filter").GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(10);

        await nov30.ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/past-nights/2026-11-30");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Monday 30 November 2026", Level = 1 })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_past_night_shows_its_tables_with_the_host_counted_once_the_games_offered_who_came_and_the_nights_either_side(bool phone)
    {
        var page = await SignInAsync("/past-nights/2026-11-30", phone);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Monday 30 November 2026", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".pn-when")).ToHaveTextAsync("18:30–22:30 · Test Venue");
        await Assertions.Expect(page.Locator(".pn-facts")).ToContainTextAsync("10 tables");
        await Assertions.Expect(page.Locator(".pn-facts")).ToContainTextAsync("42 people seated");
        await Assertions.Expect(page.Locator(".pn-facts")).ToContainTextAsync("37 games offered");

        var tables = page.Locator("ol.pn-tables > li");
        await Assertions.Expect(tables).ToHaveCountAsync(10);
        // Vantage: Willow Carter hosts, with Nina, Oscar and Violet: 4 players, the host counted once.
        foreach (var (game, host, count) in new[] { ("Vantage", "Willow Carter", 4), ("Dinosaur Island", "Alex Archer", 4), ("Keyflower", "Finn Irving", 5) })
        {
            var t = tables.Filter(new() { HasText = game });
            await Assertions.Expect(t.Locator("h3")).ToContainTextAsync(game);
            await Assertions.Expect(t).ToContainTextAsync($"Hosted by {host} · {count} players");
        }

        await Assertions.Expect(tables.Filter(new() { HasText = "Vantage" }).Locator(".pn-players")).ToHaveTextAsync(new Regex("^Nina( P\\.)?, Oscar( R\\.)?, Violet( Y\\.)?$"));
        var games = page.Locator("ul.pn-games > li");
        // The night's sign-up sheet gives it its 13 hosts' nominations, so the page lists 37 games offered (three more since its unresolved games got their best BGG match):
        // the 10 that ran say so, the rest got no table.
        await Assertions.Expect(games).ToHaveCountAsync(37);
        // Waited for, not read once: the games list can reach 37 before each one's "Ran" line has rendered.
        await Assertions.Expect(games.Filter(new() { HasTextRegex = new Regex("Ran") })).ToHaveCountAsync(10);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Who came (42)" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("ul.pn-who > li")).ToHaveCountAsync(42);
        // Two people share a first name: the surname initial tells them apart.
        await Assertions.Expect(page.Locator("ul.pn-who > li", new() { HasTextRegex = new Regex("^Willow C\\.$") })).ToHaveCountAsync(1);

        // Previous skips the cancelled 23 November; next is the 2 December night.
        var other = page.Locator("nav.pn-other");
        await Assertions.Expect(other.Locator("a[rel=prev]")).ToHaveAttributeAsync("href", "/past-nights/2026-11-16");
        await Assertions.Expect(other.Locator("a[rel=next]")).ToHaveAttributeAsync("href", "/past-nights/2026-12-02");
        await Assertions.Expect(other.Locator("a[rel=prev]")).ToContainTextAsync(phone ? "16 Nov 2026" : "Monday 16 November 2026");
        await MyPagesTests.NoSideScrollAsync(page);
        if (phone)
        {
            // Board 33b: the tables stack in one column.
            var boxes = await tables.EvaluateAllAsync<double[]>("els => els.slice(0, 2).map(e => e.getBoundingClientRect().left)");
            Assert.Equal(boxes[0], boxes[1]);
        }

        await MyPagesTests.Shot(page, phone ? "past-night-375.png" : "past-night-1280.png");

        // The night with a nomination that got no table.
        await other.Locator("a[rel=next]").ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/past-nights/2026-12-02");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Wednesday 2 December 2026", Level = 1 })).ToBeVisibleAsync();
        var noTable = page.Locator("ul.pn-games > li", new() { HasText = app.NoTableGame });
        await Assertions.Expect(noTable).ToContainTextAsync("No table");
        await Assertions.Expect(noTable.First).ToContainTextAsync("Host " + app.NoTableHost);
        await Assertions.Expect(page.Locator("ul.pn-games > li", new() { HasText = "Ran" }).First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("ol.pn-tables > li").First).ToContainTextAsync(new Regex(@"Hosted by .+ · \d+ players?"));
    }

    [Fact]
    public async Task The_API_and_MCP_give_the_same_past_night_and_search_by_year()
    {
        await using var mcp = await app.ConnectAsync();
        var night = await mcp.CallToolAsync("get_past_night", new Dictionary<string, object?> { ["date"] = "2026-11-30" }, cancellationToken: Ct);
        Assert.NotEqual(true, night.IsError);
        var text = string.Join("", night.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(c => c.Text));
        Assert.Contains("Willow Carter", text, StringComparison.Ordinal);
        Assert.Contains("\"playerCount\":4", text.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);

        var list = await mcp.CallToolAsync("list_past_nights", new Dictionary<string, object?> { ["search"] = "Willow Carter", ["year"] = 2026 }, cancellationToken: Ct);
        Assert.NotEqual(true, list.IsError);
        Assert.Contains("2026-11-30", string.Join("", list.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(c => c.Text)), StringComparison.Ordinal);

        var none = await mcp.CallToolAsync("get_past_night", new Dictionary<string, object?> { ["date"] = "2026-11-23" }, cancellationToken: Ct);
        Assert.True(none.IsError);
    }
}
