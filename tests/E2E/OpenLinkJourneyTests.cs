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
    public async Task A_newcomer_registers_and_votes_in_under_60_seconds_and_others_see_the_count_live()
    {
        // Gus, already registered, has the page open on their phone.
        var watcherPage = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await watcherPage.GotoAsync(app.BaseUrl + app.OpenLinkPath);
        await WaitUntilLive(watcherPage);
        await watcherPage.GetByLabel("Pick your name").SelectOptionAsync(new SelectOptionValue { Label = "Gus" });
        await watcherPage.GetByRole(AriaRole.Button, new() { Name = "That's me" }).ClickAsync();
        await Assertions.Expect(watcherPage.GetByRole(AriaRole.Heading, new() { Name = "Hi Gus, rank your top 3" })).ToBeVisibleAsync();
        var watched = watcherPage.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Wingspan" }).Filter(new() { HasText = "Hosted by" });
        await Assertions.Expect(watched).ToContainTextAsync("0 people have ranked it");

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } })).NewPageAsync();
        var clock = Stopwatch.StartNew();

        await page.GotoAsync(app.BaseUrl + app.OpenLinkPath);
        await WaitUntilLive(page);
        await page.GetByLabel("New here? Type your name").FillAsync("Quinn E2E");
        await page.GetByRole(AriaRole.Button, new() { Name = "Register" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Hi Quinn E2E, rank your top 3" })).ToBeVisibleAsync();

        var first = page.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Wingspan" });
        var second = page.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Azul" });
        await first.GetByRole(AriaRole.Button, new() { Name = "Rank", Exact = true }).ClickAsync();
        await second.GetByRole(AriaRole.Button, new() { Name = "Rank", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save my votes" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Votes saved.")).ToBeAttachedAsync();

        clock.Stop();
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"Took {clock.Elapsed}.");

        var ranked = page.GetByRole(AriaRole.List, new() { Name = "Your ranked games" });
        await Assertions.Expect(ranked.GetByRole(AriaRole.Listitem).First).ToContainTextAsync("Wingspan");

        // The watcher's page updates without a reload, and shows counts only.
        await Assertions.Expect(watched).ToContainTextAsync("1 person has ranked it", new() { Timeout = 10_000 });
        await Assertions.Expect(watcherPage.GetByText("Quinn E2E")).ToHaveCountAsync(0);
    }

    // The page is prerendered; typing before the live connection starts is lost.
    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
