using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A member's own pages: Home with board 6b's "Your pages" (boards 6 and 6b), My account with the BGG username
/// (board 22, T237), Notifications at /me/emails (board 19) and Past nights (board 20, T235), each on a desktop
/// (1280×900) and a phone (375×812).
/// </summary>
[Collection(AppCollection.Name)]
public class MyPagesTests(RunningApp app)
{
    internal static BrowserNewContextOptions Size(bool phone) => phone
        ? new BrowserNewContextOptions { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true }
        : new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 900 } };

    private async Task<IPage> SignInAsync(string who, string path, bool phone)
    {
        var page = await (await app.Browser.NewContextAsync(Size(phone))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = who }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        return page;
    }

    internal static async Task NoSideScrollAsync(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"), "The page scrolls sideways.");

    internal static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("ME_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Home_shows_the_next_night_and_every_page_of_yours_and_the_organisers(bool phone)
    {
        var page = await SignInAsync("Alex Organiser", "/organiser", phone);
        await page.GotoAsync(app.BaseUrl + "/");

        await Assertions.Expect(page.GetByText("Next game night")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "See who's coming and pick games" })).ToHaveAttributeAsync("href", new Regex("^/n/[^/]+/nights/"));
        var yours = page.GetByRole(AriaRole.List, new() { Name = "Your pages" });
        await Assertions.Expect(yours.Locator("a.tile strong")).ToContainTextAsync(["Nights", "Host games", "Your table", "Past nights", "My account"]);
        await Assertions.Expect(yours.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^My account") })).ToHaveAttributeAsync("href", "/me");
        await Assertions.Expect(yours.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Past nights") })).ToHaveAttributeAsync("href", "/past-nights");
        var organise = page.GetByRole(AriaRole.List, new() { Name = "Organise" });
        await Assertions.Expect(organise.Locator("a.tile strong")).ToHaveTextAsync(["Dashboard", "Nights and series", "Build tables", "Members", "Policies", "Club settings", "Audit trail"]);
        await Assertions.Expect(organise.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Dashboard") })).ToContainTextAsync("have picked");

        // Not on Home (open questions on board 6b): an Admin section, a Notifications tile, the AI assistant.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Admin", Exact = true })).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("a[href*='ai-assistant']")).ToHaveCountAsync(0);
        await NoSideScrollAsync(page);
        await Shot(page, phone ? "home-phone-375.png" : "home-desktop-1280.png");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_sets_and_clears_their_BGG_username_on_My_account(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/me", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "My account", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".me-value")).ToContainTextAsync("@");
        await Assertions.Expect(page.GetByLabel("Your name")).ToHaveValueAsync("Dana Player");

        // The Me menu reaches it; the AI assistant page is linked only from here.
        var settings = page.GetByRole(AriaRole.Navigation, new() { Name = "Your settings" });
        await Assertions.Expect(settings.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Notifications") })).ToHaveAttributeAsync("href", "/me/emails");
        await Assertions.Expect(settings.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Use with your AI assistant") })).ToHaveAttributeAsync("href", "/me/ai-assistant");
        await Assertions.Expect(page.Locator("#me-menu a[href='/me']")).ToHaveTextAsync("My account");
        await NoSideScrollAsync(page);
        await Shot(page, phone ? "me-phone-375.png" : "me-desktop-1280.png");

        var bgg = page.GetByLabel("BoardGameGeek username (optional)");
        await bgg.FillAsync(phone ? "dana_phone" : "dana_desk");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("BoardGameGeek username (optional)")).ToHaveValueAsync(phone ? "dana_phone" : "dana_desk");

        // Someone else's name is refused, and nothing else changes.
        await page.GetByLabel("Your name").FillAsync("Alex Organiser");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("already uses that name");
        await page.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Your name")).ToHaveValueAsync("Dana Player");

        await page.GetByLabel("BoardGameGeek username (optional)").FillAsync("");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^My account") })).ToContainTextAsync("BGG username not set");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_chooses_their_email_notifications_and_the_old_address_still_works(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/me/channels", phone);
        await page.WaitForURLAsync(app.BaseUrl + "/me/emails");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Notifications", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Email goes to .+@") })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".nt-table tbody th")).ToContainTextAsync(["Nominations open", "Voting open", "Voting closes soon", "Tables published", "Your seat changed"]);
        await NoSideScrollAsync(page);
        await Shot(page, phone ? "notifications-phone-375.png" : "notifications-desktop-1280.png");

        var tables = page.GetByLabel("Tables published by email");
        await Assertions.Expect(tables).ToBeCheckedAsync();
        await tables.UncheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your notifications are saved.");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Tables published by email")).Not.ToBeCheckedAsync();

        await page.GetByLabel("Tables published by email").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save" }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your notifications are saved.");
        await page.GetByRole(AriaRole.Link, new() { Name = "Cancel" }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/me");
    }
}

/// <summary>Past nights (board 20, T235) on its own club: the sample night's tables are published, then the night is dated last week.</summary>
public class PastNightsTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Members_see_past_nights_with_their_tables_and_search_them_on_a_desktop_and_a_phone()
    {
        string game;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var alex = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
            var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
            var arrange = sp.GetRequiredService<IArrangeSeating>();
            Assert.True((await arrange.BuildAsync(night, "Borda", null, alex, Ct)).IsSuccess);
            Assert.True((await arrange.PublishAsync(night, alex, Ct)).IsSuccess);
            game = (await sp.GetRequiredService<GameKnights.Api.Screens.SeatingScreen>().PublishedTablesAsync(night, Ct))![0].GameName;
            var lastWeek = DateOnly.FromDateTime(DateTime.Today.AddDays(-7)).ToString("yyyy-MM-dd");
            var db = sp.GetRequiredService<GameNightsDbContext>();
            var id = night.Value.ToString().ToUpperInvariant();
            Assert.Equal(1, await db.Database.ExecuteSqlAsync($"UPDATE gamenights_GameNight SET Date = {lastWeek} WHERE upper(Id) = {id}", Ct));
        }

        foreach (var phone in new[] { false, true })
        {
            var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
            await page.GotoAsync(app.BaseUrl + "/past-nights");
            await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
            await page.WaitForURLAsync(app.BaseUrl + "/past-nights");
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Past nights", Exact = true })).ToBeVisibleAsync();
            var night = page.Locator("article.hi-night").First;
            await Assertions.Expect(night).ToContainTextAsync("Closed");
            await Assertions.Expect(night.Locator(".hi-fact")).ToContainTextAsync(new Regex(@"\d+ tables? · \d+ seated"));
            await Assertions.Expect(night.GetByRole(AriaRole.Heading, new() { Name = game })).ToBeVisibleAsync();
            await MyPagesTests.NoSideScrollAsync(page);
            await MyPagesTests.Shot(page, phone ? "past-nights-phone-375.png" : "past-nights-desktop-1280.png");

            await page.GetByLabel("Game").FillAsync("No such game anywhere");
            await page.GetByRole(AriaRole.Button, new() { Name = "Show nights" }).ClickAsync();
            await Assertions.Expect(page.GetByText("No past nights match.")).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
            await page.GetByLabel("Game").FillAsync(game[..3]);
            await page.GetByRole(AriaRole.Button, new() { Name = "Show nights" }).ClickAsync();
            await Assertions.Expect(page.Locator("article.hi-night")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator(".hi-filter .me-hint")).ToHaveTextAsync(new Regex($"^Showing 1 night with {Regex.Escape(game[..3])}"));
        }

        // Visitors don't see it: the page asks them to sign in.
        var visitor = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await visitor.GotoAsync(app.BaseUrl + "/past-nights");
        await Assertions.Expect(visitor.GetByRole(AriaRole.Heading, new() { Name = "Past nights", Exact = true })).ToHaveCountAsync(0);
    }
}
