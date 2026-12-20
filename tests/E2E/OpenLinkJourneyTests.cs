using System.Diagnostics;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>The app on a real port with the sample club, on a throwaway SQLite file (no Docker).</summary>
public sealed class RunningApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public string BaseUrl { get; private set; } = "";
    /// <summary>The club link, read afresh each time: a test may reset it.</summary>
    public string ClubLinkPath => "/n/" + Uri.EscapeDataString(Token());

    /// <summary>The club link opened on the current night.</summary>
    public string NightPath => ClubLinkPath + "/nights/" + CurrentNight.Value;

    public GameNightId CurrentNight { get; private set; }
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;
    public IServiceProvider Services => _factory.Services;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');

        using (var scope = _factory.Services.CreateScope())
        {
            var nights = scope.ServiceProvider.GetRequiredService<IGameNightQueries>();
            var night = await nights.GetCurrentAsync(default) ?? throw new InvalidOperationException("Sample club has no game night.");
            CurrentNight = night.Id;

            // #113: the club starts on Sheet view. The journeys here test the Night page, so this club's Default view is the
            // Night page; Sheet view's own journeys open it with ?view=SheetView.
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(default))[0];
            var set = await scope.ServiceProvider.GetRequiredService<IChangeClubSettings>().ChangeAsync(
                new ClubSettingsChange(DemocracyDefaultView: GameKnights.People.Contracts.DemocracyView.NightPage), organiser, default);
            if (!set.IsSuccess)
            {
                throw new InvalidOperationException(set.Refusal!.Message);
            }
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
    }

    private string? _token;

    /// <summary>The same token while the link stays current (each signing differs), a fresh one after a reset.</summary>
    private string Token()
    {
        using var scope = _factory.Services.CreateScope();
        var link = scope.ServiceProvider.GetRequiredService<IClubLink>();
        if (_token is null || !link.IsCurrentAsync(_token, default).GetAwaiter().GetResult())
        {
            _token = link.GetTokenAsync(default).GetAwaiter().GetResult();
        }

        return _token;
    }

    /// <summary>True when a club link URL or path (/n/{link}...) carries the club's current link.</summary>
    public bool IsCurrentClubLink(string url)
    {
        var path = url.StartsWith("http", StringComparison.Ordinal) ? new Uri(url).AbsolutePath : url;
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        using var scope = _factory.Services.CreateScope();
        return segments is ["n", var token, ..]
            && scope.ServiceProvider.GetRequiredService<IClubLink>().IsCurrentAsync(Uri.UnescapeDataString(token), default).GetAwaiter().GetResult();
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

/// <summary>One app for every journey: starting two at once races for a port.</summary>
[CollectionDefinition(Name)]
public sealed class AppCollection : ICollectionFixture<RunningApp>
{
    public const string Name = "app";
}

[Collection(AppCollection.Name)]
public class OpenLinkJourneyTests(RunningApp app)
{
    [Fact]
    public async Task A_newcomer_adds_their_name_and_picks_in_under_60_seconds_and_everyone_sees_them_live()
    {
        // Someone already has the page open on their phone. Votes are open (FR-018, FR-032).
        var watcherPage = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await watcherPage.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(watcherPage);
        var picks = watcherPage.GetByRole(AriaRole.Table);
        await Assertions.Expect(picks).ToContainTextAsync("Frankie");
        await Assertions.Expect(picks.GetByRole(AriaRole.Row).Filter(new() { HasText = "Alex" })).ToContainTextAsync("signed in");

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } })).NewPageAsync();
        var clock = Stopwatch.StartNew();

        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await page.GetByLabel("Not on the list? Type your name").FillAsync("Quinn");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
        // The vote screen (design canvas: Edit picks): 1st, 2nd and 3rd buttons on each game.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Quinn's picks", Exact = true })).ToBeVisibleAsync();
        await WaitUntilLive(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Wingspan" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Quinn's picks saved.")).ToBeAttachedAsync();

        clock.Stop();
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"Took {clock.Elapsed}.");

        // The watcher's page updates without a reload, with Quinn's name next to their picks.
        var quinn = watcherPage.GetByRole(AriaRole.Row).Filter(new() { HasText = "Quinn" });
        await Assertions.Expect(quinn).ToContainTextAsync("Wingspan · Azul", new() { Timeout = 10_000 });
        var wingspan = watcherPage.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Wingspan" }).Filter(new() { HasText = "Host Alex" });
        // Alex hosts Wingspan, so it is already Alex's default 1st (FR-016a); Quinn joins them.
        await Assertions.Expect(wingspan).ToContainTextAsync(new System.Text.RegularExpressions.Regex("1st [^·]*Quinn"));

        // Anyone can change a name-only person's picks from another phone.
        await quinn.GetByRole(AriaRole.Button, new() { Name = "Edit Quinn's picks" }).ClickAsync();
        await Assertions.Expect(watcherPage.GetByRole(AriaRole.Heading, new() { Name = "Quinn's picks", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(watcherPage.GetByRole(AriaRole.Button, new() { Name = "Picked 1st: Wingspan" })).ToHaveAttributeAsync("aria-pressed", "true");
    }

    // The page is prerendered; typing before the live connection starts is lost.
    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
