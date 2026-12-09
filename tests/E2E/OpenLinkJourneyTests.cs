using System.Diagnostics;
using BoardGameClub.GameNights.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace BoardGameClub.Tests.E2E;

/// <summary>The app on a real port with the sample club, on a throwaway SQLite file (no Docker).</summary>
public sealed class RunningApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public string BaseUrl { get; private set; } = "";
    public string OpenLinkPath { get; private set; } = "";
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;
    public IServiceProvider Services => _factory.Services;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');

        using (var scope = _factory.Services.CreateScope())
        {
            var nights = scope.ServiceProvider.GetRequiredService<IGameNightQueries>();
            var night = await nights.GetCurrentAsync(default) ?? throw new InvalidOperationException("Sample club has no game night.");
            OpenLinkPath = "/n/" + await nights.GetOpenLinkTokenAsync(night.Id, default);
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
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
        await watcherPage.GotoAsync(app.BaseUrl + app.OpenLinkPath);
        await WaitUntilLive(watcherPage);
        var picks = watcherPage.GetByRole(AriaRole.Table);
        await Assertions.Expect(picks).ToContainTextAsync("Frankie");
        await Assertions.Expect(picks.GetByRole(AriaRole.Row).Filter(new() { HasText = "Alex" })).ToContainTextAsync("signed in");

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } })).NewPageAsync();
        var clock = Stopwatch.StartNew();

        await page.GotoAsync(app.BaseUrl + app.OpenLinkPath);
        await WaitUntilLive(page);
        await page.GetByLabel("Not on the list? Type your name").FillAsync("Quinn");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Quinn's picks" })).ToBeVisibleAsync();

        await page.GetByLabel("1st").SelectOptionAsync(new SelectOptionValue { Label = "Wingspan" });
        await page.GetByLabel("2nd").SelectOptionAsync(new SelectOptionValue { Label = "Azul" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Quinn's picks saved.")).ToBeAttachedAsync();

        clock.Stop();
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"Took {clock.Elapsed}.");

        // The watcher's page updates without a reload, with Quinn's name next to their picks.
        var quinn = watcherPage.GetByRole(AriaRole.Row).Filter(new() { HasText = "Quinn" });
        await Assertions.Expect(quinn).ToContainTextAsync("Wingspan · Azul", new() { Timeout = 10_000 });
        var wingspan = watcherPage.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Wingspan" }).Filter(new() { HasText = "Hosted by" });
        await Assertions.Expect(wingspan).ToContainTextAsync("1st Quinn");

        // Anyone can change a name-only person's picks from another phone.
        await quinn.GetByRole(AriaRole.Button, new() { Name = "Edit Quinn's picks" }).ClickAsync();
        await Assertions.Expect(watcherPage.GetByRole(AriaRole.Heading, new() { Name = "Quinn's picks" })).ToBeVisibleAsync();
        await Assertions.Expect(watcherPage.GetByLabel("1st").Locator("option:checked")).ToHaveTextAsync("Wingspan");
    }

    // The page is prerendered; typing before the live connection starts is lost.
    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
