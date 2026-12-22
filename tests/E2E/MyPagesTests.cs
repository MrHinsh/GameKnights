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
/// (board 22, T237), Notifications at /me/notifications (board 19) and Past nights (board 20, T235), each on a desktop
/// (1280×900) and a phone (375×812).
/// </summary>
[Collection(AppCollection.Name)]
public class MyPagesTests(RunningApp app)
{
    internal static BrowserNewContextOptions Size(bool phone) => phone
        ? new BrowserNewContextOptions { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true }
        : new BrowserNewContextOptions { ViewportSize = new() { Width = 1280, Height = 900 } };

    private async Task<IPage> SignInAsync(string who, string path, bool phone, string? init = null)
    {
        var page = await (await app.Browser.NewContextAsync(Size(phone))).NewPageAsync();
        if (init is not null)
        {
            await page.AddInitScriptAsync(init);
        }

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
    public async Task Home_shows_the_next_night_your_pages_the_organisers_and_the_admins(bool phone)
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
        await Assertions.Expect(organise.Locator("a.tile strong")).ToHaveTextAsync(["Organise", "Night control", "Series", "Build tables", "Members", "Policies", "Club settings", "Audit trail"]);
        await Assertions.Expect(organise.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Organise") })).ToContainTextAsync("have picked");

        // Build tables works while voting is open, so its tile says so rather than "Opens when voting closes" (UX-0005).
        var build = organise.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Build tables") });
        await Assertions.Expect(build).Not.ToContainTextAsync("Opens when voting closes");
        if (await page.Locator(".hm-facts").InnerTextAsync() is var facts && facts.Contains("voting open", StringComparison.Ordinal))
        {
            await Assertions.Expect(build).ToContainTextAsync("Voting still open: drafts only");
        }

        await Assertions.Expect(organise.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Members") })).ToContainTextAsync(new Regex(@"\d+ members?( · \d+ new)?"));

        // Board 6b's Admin section, for system admins (Alex is one): the built Admin pages.
        var admin = page.GetByRole(AriaRole.List, new() { Name = "Admin" });
        await Assertions.Expect(admin.Locator("a.tile strong")).ToHaveTextAsync(["Theme", "Email", "Import and export", "Backups", "System admins"]);
        await Assertions.Expect(admin.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Email") })).ToContainTextAsync(new Regex("Email is (on|off)"));

        // Not on Home, by decision: a Notifications tile and the AI assistant.
        await Assertions.Expect(page.Locator("main a[href='/me/notifications']")).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("a[href*='ai-assistant']")).ToHaveCountAsync(0);

        // Layout C: Past nights sits under Nights in the header, and in the Me menu on a phone.
        await Assertions.Expect(page.Locator(phone ? "#me-menu a.me-past" : "header a.areas-sub").First).ToHaveAttributeAsync("href", "/past-nights");
        await NoSideScrollAsync(page);
        await Shot(page, phone ? "home-phone-375.png" : "home-desktop-1280.png");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_Me_menu_names_you_by_Your_name_and_follows_a_rename(bool phone)
    {
        // #42: "Your name" is the only name that represents a person; the menu does not use the sign-in service's name.
        var page = await SignInAsync("Dana Player", "/me", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var menu = phone ? page.Locator(".tabbar button[popovertarget='me-menu']") : page.Locator(".topbar .me-toggle");
        var renamed = phone ? "Dana P (phone)" : "Dana P (desk)";
        var form = page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        try
        {
            if (!phone)
            {
                await Assertions.Expect(menu).ToContainTextAsync("Dana Player");
            }

            await page.GetByLabel("Your name").FillAsync(renamed);
            await form.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
            await page.GotoAsync(app.BaseUrl + "/past-nights");
            await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
            if (phone)
            {
                // On a phone the tab bar's Me shows no name, and nothing on the page names Dana the old way.
                await Assertions.Expect(menu).ToHaveTextAsync("Me");
                await Assertions.Expect(page.GetByText("Dana Player")).ToHaveCountAsync(0);
            }
            else
            {
                await Assertions.Expect(menu).ToContainTextAsync(renamed);
            }
            await NoSideScrollAsync(page);
        }
        finally
        {
            await page.GotoAsync(app.BaseUrl + "/me");
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await page.GetByLabel("Your name").FillAsync("Dana Player");
            await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_sets_and_clears_their_BGG_username_on_My_account(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/me", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "My account", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-signin]")).ToContainTextAsync("@");
        await Assertions.Expect(page.GetByLabel("Your name")).ToHaveValueAsync("Dana Player");

        // The Me menu reaches it; the AI assistant page is linked only from here.
        var settings = page.GetByRole(AriaRole.Navigation, new() { Name = "Your settings" });
        await Assertions.Expect(settings.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Notifications") })).ToHaveAttributeAsync("href", "/me/notifications");
        await Assertions.Expect(settings.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^AI assistant") })).ToHaveAttributeAsync("href", "/me/ai-assistant");
        await Assertions.Expect(page.Locator("#me-menu a[href='/me']")).ToHaveTextAsync("My account");
        await NoSideScrollAsync(page);
        await Shot(page, phone ? "me-phone-375.png" : "me-desktop-1280.png");

        var bgg = page.GetByLabel("BGG username");
        await bgg.FillAsync(phone ? "dana_phone" : "dana_desk");
        await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("BGG username")).ToHaveValueAsync(phone ? "dana_phone" : "dana_desk");

        // Someone else's name is refused, and nothing else changes.
        await page.GetByLabel("Your name").FillAsync("Alex Organiser");
        await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToContainTextAsync("already uses that name");
        await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Your name")).ToHaveValueAsync("Dana Player");

        // Board Game Arena (T242): set, kept after a reload, cleared.
        var bga = page.GetByLabel("Board Game Arena username (optional)");
        await bga.FillAsync(phone ? "dana_bga_p" : "dana_bga_d");
        await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Board Game Arena username (optional)")).ToHaveValueAsync(phone ? "dana_bga_p" : "dana_bga_d");
        await page.GetByLabel("Board Game Arena username (optional)").FillAsync("");

        await page.GetByLabel("BGG username").FillAsync("");
        await page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" }).GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your account is saved.");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Board Game Arena username (optional)")).ToHaveValueAsync("");
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^My account") })).ToContainTextAsync("BGG username not set");
    }

    /// <summary>
    /// #113, MyAccount.dc.html: one save bar for the whole page. It counts and saves You, Notifications email and Democracy
    /// together; when one is refused it says why and keeps that change, and what had been changed elsewhere is not lost.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task My_account_saves_every_section_from_one_bar_and_a_refused_one_loses_nothing(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/me", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var bar = page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        var save = bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });
        var bga = page.GetByLabel("Board Game Arena username (optional)");
        var email = page.GetByLabel("Send the club's emails to");
        var view = page.Locator("[data-democracy] input[type=radio]");
        // The bar's is the page's only Save, and the page draws the board's words.
        await Assertions.Expect(page.Locator("button").Filter(new() { HasTextRegex = new Regex("^Save") })).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".me-page details.help-card summary")).ToHaveTextAsync("Help · My account");
        await Assertions.Expect(page.GetByText("The new address is used at once. No confirmation email is sent. Organisers see only whether a member can get email and its delivery status, never the address.")).ToBeVisibleAsync();
        var (wasEmail, wasView) = (await email.InputValueAsync(), await view.First.IsCheckedAsync());
        try
        {
            await bga.FillAsync("dana_one_bar");
            await email.FillAsync("not an email");
            await view.Nth(wasView ? 1 : 0).CheckAsync();
            await Assertions.Expect(bar).ToContainTextAsync("3 unsaved changes");
            await save.ClickAsync();
            await Assertions.Expect(bar).ToContainTextAsync("Enter an email address");
            await Assertions.Expect(email).ToHaveValueAsync("not an email");
            await Assertions.Expect(bga).ToHaveValueAsync("dana_one_bar");
            await Assertions.Expect(view.Nth(wasView ? 1 : 0)).ToBeCheckedAsync();

            await email.FillAsync("dana.bar@example.net");
            await save.ClickAsync();
            await Assertions.Expect(bar).ToContainTextAsync("Saved ✓");
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await Assertions.Expect(bga).ToHaveValueAsync("dana_one_bar");
            await Assertions.Expect(email).ToHaveValueAsync("dana.bar@example.net");
            await Assertions.Expect(view.Nth(wasView ? 1 : 0)).ToBeCheckedAsync();
            await Assertions.Expect(page.Locator("[data-state]")).ToHaveTextAsync("Saved. The club's emails go to dana.bar@example.net.");
        }
        finally
        {
            await bga.FillAsync("");
            await email.FillAsync(wasEmail);
            await view.Nth(wasView ? 0 : 1).CheckAsync();
            if (await save.IsVisibleAsync())
            {
                await save.ClickAsync();
                await Assertions.Expect(bar).ToContainTextAsync("Saved ✓");
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_reads_how_to_connect_an_AI_assistant_from_My_account(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/me", phone);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^AI assistant") }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/me/ai-assistant");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "AI assistant", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#mcp-address")).ToHaveTextAsync(app.BaseUrl.TrimEnd('/') + "/mcp");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^[123]\\. ") })).ToHaveTextAsync(
            ["1. Copy the server address", "2. Add it to your assistant", "3. What you can ask it"]);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Copy" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("Organisers can also run the night through it.")).ToHaveCountAsync(0);
        await NoSideScrollAsync(page);
        await Shot(page, phone ? "ai-assistant-phone-375.png" : "ai-assistant-desktop-1280.png");

        // Signed out, it shows locked.
        var visitor = await (await app.Browser.NewContextAsync(Size(phone))).NewPageAsync();
        await visitor.GotoAsync(app.BaseUrl + "/me/ai-assistant");
        await Assertions.Expect(visitor.GetByText("Login required")).ToBeVisibleAsync();
        await Assertions.Expect(visitor.GetByRole(AriaRole.Link, new() { Name = "Create an account" })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_who_is_not_a_system_admin_sees_no_Admin_or_Organise_section_on_Home(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/me", phone);
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Your pages" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Admin", Exact = true })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Organise", Exact = true })).ToHaveCountAsync(0);
    }

    // A browser push service is not reachable from the test browser: the page's own flow runs, with the browser's
    // permission prompt and its push subscription stood in for.
    private const string FakePush = """
        (() => {
          let sub = null;
          Notification.requestPermission = async () => 'granted';
          PushManager.prototype.getSubscription = async function () { return sub; };
          PushManager.prototype.subscribe = async function () {
            sub = { endpoint: 'https://push.example.test/' + Math.random().toString(36).slice(2),
                    toJSON() { return { endpoint: this.endpoint, keys: { p256dh: 'BTestP256dh', auth: 'TestAuth' } }; },
                    async unsubscribe() { sub = null; return true; } };
            return sub;
          };
        })();
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_member_chooses_email_and_browser_per_notification_and_turns_this_browser_on(bool phone)
    {
        var page = await SignInAsync("Dana Player", "/me/channels", phone, FakePush);
        await page.WaitForURLAsync(app.BaseUrl + "/me/notifications");
        await page.GotoAsync(app.BaseUrl + "/me/emails");
        await page.WaitForURLAsync(app.BaseUrl + "/me/notifications");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Notifications", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Email goes to .+@") })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".nt-table tbody th")).ToContainTextAsync([
            "Nominations open", "Voting open", "Voting closes soon · 1st reminder", "Voting closes soon · 2nd reminder",
            "Voting closes soon · 3rd reminder", "You have a place", "Tables published", "Your seat changed"]);
        // #114 SC-004a: today's help and "when" text, which the page now takes from the API and holds none of itself.
        await Assertions.Expect(page.Locator(".nt-table tbody th .me-hint")).ToHaveTextAsync([
            "When the Host call opens and hosts can put games forward", "When sign-up and picks open", "Only where voting's close is scheduled",
            "When you're on the Reserves List and a place comes free.", "Which table you're at, with a link to the tables", "If an organiser moves you after the tables are out", "If a night you're coming to is cancelled",
            "If a night you're coming to moves to another date", "If you become an organiser or step down", "Organisers: when a member says which name on the list is theirs"]);
        var reminder = new Regex("^(.+ before the close|The club doesn't send this reminder)$");
        await Assertions.Expect(page.Locator(".nt-table tbody td.nt-when")).ToHaveTextAsync([
            new Regex("^When it opens$"), new Regex("^When it opens$"), reminder, reminder, reminder, new Regex("^When it happens$"), new Regex("^When an organiser publishes$"),
            new Regex("^When it happens$"), new Regex("^When it happens$"), new Regex("^When it happens$"), new Regex("^When it happens$"), new Regex("^When it happens$")]);

        // The banner turns this browser on; then it says so and offers to turn it off.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Browser notifications are off on this device" })).ToBeVisibleAsync();
        await NoSideScrollAsync(page);
        await Shot(page, phone ? "notifications-phone-375.png" : "notifications-desktop-1280.png");
        await page.GetByRole(AriaRole.Button, new() { Name = "Turn on notifications" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Browser notifications are on on this device" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Browser notifications are on on this device.");

        // Email and browser are ticked separately, and both are kept.
        var tables = page.GetByLabel("Tables published by email");
        await Assertions.Expect(tables).ToBeCheckedAsync();
        await tables.UncheckAsync();
        await page.GetByLabel("Voting closes soon · 2nd reminder in the browser").CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your notifications are saved.");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Tables published by email")).Not.ToBeCheckedAsync();
        await Assertions.Expect(page.GetByLabel("Voting closes soon · 2nd reminder in the browser")).ToBeCheckedAsync();
        await Assertions.Expect(page.GetByLabel("Voting closes soon · 2nd reminder by email")).ToBeCheckedAsync();

        await page.GetByLabel("Tables published by email").CheckAsync();
        await page.GetByLabel("Voting closes soon · 2nd reminder in the browser").UncheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Your notifications are saved.");
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToBeHiddenAsync(new() { Timeout = 5000 });
        await page.GetByRole(AriaRole.Link, new() { Name = "My account" }).First.ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/me");
    }
}

/// <summary>Past nights (board 20 v2, T235) on its own club: the sample night's tables are published, then the night is dated last week.</summary>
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
            // PastNights.dc.html: a compact row (phone) or a table row (desktop), the date with its year, its tables and people.
            var when = DateTime.Today.AddDays(-7).ToString("ddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"));
            var rows = phone ? page.Locator("ul.compact-list-rows > li") : page.GetByRole(AriaRole.Table, new() { Name = "Past nights" }).Locator("tbody tr");
            await Assertions.Expect(rows.First).ToContainTextAsync(when);
            if (phone)
            {
                await Assertions.Expect(rows.First).ToContainTextAsync(new Regex(@"\d+ tables? · \d+ (people|person)"));
            }

            await MyPagesTests.NoSideScrollAsync(page);
            await MyPagesTests.Shot(page, phone ? "past-nights-phone-375.png" : "past-nights-desktop-1280.png");

            var search = page.GetByLabel("Search: game, host or player");
            await search.FillAsync("No such game anywhere");
            await Assertions.Expect(page.GetByText("Nothing matches.")).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Clear filters" }).ClickAsync();
            var part = game.Split(' ')[0][..Math.Min(4, game.Split(' ')[0].Length)];
            await search.FillAsync(part);
            await Assertions.Expect(rows).ToHaveCountAsync(1);
            // The row opens the night, with the game at its table.
            if (phone)
            {
                await rows.First.Locator(".cl-sum").ClickAsync();
            }

            await rows.First.GetByRole(AriaRole.Link).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = DateTime.Today.AddDays(-7).ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB")), Level = 1 })).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("ol.pn-tables h3", new() { HasText = game })).ToHaveCountAsync(1);
        }
        // Visitors don't see it: the page asks them to sign in.
        var visitor = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await visitor.GotoAsync(app.BaseUrl + "/past-nights");
        await Assertions.Expect(visitor.GetByRole(AriaRole.Heading, new() { Name = "Past nights", Exact = true })).ToHaveCountAsync(0);
    }
}
