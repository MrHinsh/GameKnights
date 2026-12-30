using System.Text.RegularExpressions;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>The sample club on its own database with a browser, so a test can change the night freely.</summary>
public sealed class OwnClubApp : IAsyncLifetime, ISharedBrowser
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-own-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public IServiceProvider Services => _factory.Services;
    public string BaseUrl { get; private set; } = "";
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
    }

    /// <summary>A redeploy: a second app over the same database, which migrates it again on start.</summary>
    public WebApplicationFactory<Program> Redeploy()
    {
        var again = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _ = again.Services;
        return again;
    }

    public async ValueTask DisposeAsync()
    {
        await Browser.DisposeAsync();
        Playwright.Dispose();
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }

    /// <summary>An organiser's page, signed in through the development sign-in.</summary>
    public async Task<IPage> OrganiserAtAsync(string path, string landing)
    {
        var page = await (await Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.WaitForURLAsync(new Regex(Regex.Escape(landing) + "$"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        return page;
    }
}

/// <summary>
/// Build tables with placement rules (FR-043 to FR-045a, T134, T158, T164): the organiser seats someone against
/// a hard rule and the seat keeps its warning; drafts from two strategies are kept, compared and one used;
/// the night's own rules are changed and go back to the club's.
/// </summary>
public class BuildTablesRulesJourneyTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_organiser_seats_against_a_rule_keeps_the_warning_compares_drafts_and_changes_the_nights_rules()
    {
        // Keep-apart is on for the club, with Dana and Harper kept apart.
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var people = sp.GetRequiredService<IPeopleQueries>();
            var alex = (await people.GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
            var dana = (await people.GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player").Id;
            var harper = (await people.GetNameOnlyMembersAsync(Ct)).Single(p => p.DisplayName == "Harper").Id;
            var rules = sp.GetRequiredService<IManagePlacementRules>();
            Assert.True((await rules.ChooseAsync([new("KeepApart", true)], alex, Ct)).IsSuccess);
            // The night froze its policies when it opened, so it takes Keep-apart on its own too (T222).
            var night = (await sp.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
            Assert.True((await rules.SetNightAsync(night, [new("KeepApart", true)], alex, Ct)).IsSuccess);
            Assert.True((await rules.AddPairAsync(dana, harper, alex, Ct)).IsSuccess);
        }

        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(1280, 900);
        await BuildTablesPage.RunAsync(page, "CATAN");
        var catan = BuildTablesPage.Card(page, "CATAN");
        await Assertions.Expect(catan).ToContainTextAsync("Casey Host");

        // Seating Harper next to Dana breaks Keep-apart pairs: never refused, and the seat keeps its warning.
        await BuildTablesPage.SeatAtAsync(page, "Dana Player", "CATAN");
        await BuildTablesPage.SeatAtAsync(page, "Harper", "CATAN");
        var harperSeat = catan.Locator("li.bw-chip").Filter(new() { HasText = "Harper" });
        await Assertions.Expect(harperSeat.GetByRole(AriaRole.Alert)).ToContainTextAsync("Breaks");
        await Assertions.Expect(page.Locator(".bw-banner.why[role=alert]")).ToHaveCountAsync(0);

        // A method's preview shows on the cards; Use this takes it (any built method, noted in the club log).
        var methods = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Table building method" });
        await methods.GetByRole(AriaRole.Radio, new() { Name = "Runoff (STV)" }).ClickAsync();
        var preview = page.GetByRole(AriaRole.Region, new() { Name = "Preview of Runoff (STV)" });
        await Assertions.Expect(preview).ToContainTextAsync("noted in the club log");
        await preview.GetByRole(AriaRole.Button, new() { Name = "Use this" }).ClickAsync();
        var replace = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Replace the tables" });
        // Either it asks first, or it takes the tables at once: wait for one before looking.
        await Assertions.Expect(replace.Or(page.Locator("[aria-live=polite]").Filter(new() { HasText = "Using the Runoff (STV) tables." })).First).ToBeAttachedAsync();
        if (await replace.CountAsync() > 0)
        {
            await replace.GetByRole(AriaRole.Button, new() { Name = "Replace" }).ClickAsync();
        }

        await Assertions.Expect(page.Locator("[aria-live=polite]")).ToContainTextAsync("Using the Runoff (STV) tables.");

        // This night's own rules: Keep-apart off for this night only, then back to the club's.
        await (await BuildTablesPage.ToolAsync(page, "☰ Games by points")).ClickAsync();
        var nightRules = page.Locator("details.bw-more").Filter(new() { HasText = "This night's policies" });
        await nightRules.Locator("summary").ClickAsync();
        await nightRules.GetByRole(AriaRole.Checkbox, new() { NameRegex = new Regex("^Keep-apart") }).UncheckAsync();
        await Assertions.Expect(page.Locator("[aria-live=polite]")).ToContainTextAsync("for this night");
        await Assertions.Expect(nightRules.GetByRole(AriaRole.Checkbox, new() { NameRegex = new Regex("^Keep-apart") })).Not.ToBeCheckedAsync();
        await nightRules.GetByRole(AriaRole.Button, new() { Name = "Use the club's policies" }).ClickAsync();
        await Assertions.Expect(page.Locator("[aria-live=polite]")).ToContainTextAsync("club's policies again");
        await Assertions.Expect(nightRules.GetByRole(AriaRole.Checkbox, new() { NameRegex = new Regex("^Keep-apart") })).ToBeCheckedAsync();
    }
}

/// <summary>FR-010, T072: cancelling a night gives the organiser the text to paste into the club's WhatsApp group. Its own club, so the sample night stays for other tests.</summary>
public class CancelNoticeJourneyTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Fact]
    public async Task Cancelling_a_night_gives_the_text_to_paste_into_the_WhatsApp_group()
    {
        var page = await app.OrganiserAtAsync("/organiser/nights", "/organiser/nights");
        await page.GetByRole(AriaRole.Button, new() { Name = "Cancel this night" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Yes, cancel this night" }).ClickAsync();

        await Assertions.Expect(page.Locator("[aria-live=polite]")).ToContainTextAsync("Night cancelled.");
        var notice = page.Locator("#noticetext");
        await Assertions.Expect(notice).ToHaveValueAsync(new Regex(@": the game night on .+ is cancelled\. Sorry for the change; see the club link for the next one\."));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Tell the WhatsApp group" })).ToBeVisibleAsync();
        // The words of Night control's board (NightControl.dc.html).
        await Assertions.Expect(page.GetByText("Everyone registered with an account has been told. Paste this into the club's WhatsApp group too.")).ToBeVisibleAsync();
    }
}