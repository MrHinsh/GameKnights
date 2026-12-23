using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The scenario club (tests/assets/senario-democracy-01.json) on a real port, for the accessibility checks: past
/// nights, a series, a one-off and the weekly night with games offered. Its organiser is made a System admin too, so
/// the admin pages show as they are, not refused.
/// </summary>
public class AccessibilityApp : IAsyncLifetime, ISharedBrowser
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-a11y-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public string BaseUrl { get; private set; } = "";
    public string Organiser { get; private set; } = "";
    public string Link { get; private set; } = "";
    public GameNightId Night { get; private set; }
    public Guid? Series { get; private set; }
    public PersonId NameOnly { get; private set; }
    public DateOnly PastNight { get; private set; }
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    /// <summary>The club data file the app is seeded from.</summary>
    protected virtual string SeedFile() => Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json");

    /// <summary>The view the club's Democracy nights open in; <see cref="SheetDefaultApp"/> is the club as it starts, on Sheet view.</summary>
    protected virtual NightPresentation DefaultView => NightPresentation.Guided;

    public IServiceProvider Services => _factory.Services;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .UseSetting("Backups:Folder", _db + ".backups")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Bgg:UseRecordedStub", "true")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", SeedFile()));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        var ct = TestContext.Current.CancellationToken;

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            Organiser = (await sp.GetRequiredService<IPeopleQueries>().GetManyAsync([organiser], ct))[organiser].DisplayName;
            var admins = sp.GetRequiredService<IManageSystemAdmins>();
            var listed = await admins.ListAsync(organiser, ct);
            if (!listed.IsSuccess || !listed.Value!.Contains(organiser))
            {
                // The scenario's first sign-in became its System admin; the organiser joins them.
                var first = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(ct)).Select(a => a.Id).ToList();
                foreach (var actor in first)
                {
                    if ((await admins.AddAsync(organiser, actor, ct)).IsSuccess)
                    {
                        break;
                    }
                }
            }

            // #113: a club starts on Sheet view. The budgets and boards here are the Night page's (and /host-call opens
            // hosting on it), so this club's Default view is the Night page, as in RunningApp.
            var view = await sp.GetRequiredService<IChangeClubSettings>().ChangeAsync(
                new ClubSettingsChange(NightPresentation: DefaultView), organiser, ct);
            if (!view.IsSuccess)
            {
                throw new InvalidOperationException(view.Refusal!.Message);
            }

            var night = await ScenarioNight.GetAsync(sp, ct);
            Night = night.Id;
            Series = night.SeriesId;
            NameOnly = (await sp.GetRequiredService<IPeopleQueries>().GetNameOnlyMembersAsync(ct))[0].Id;
            PastNight = (await sp.GetRequiredService<IGameNightQueries>().GetPastAsync(ct)).Max(n => n.Date);
            Link = Uri.EscapeDataString(await sp.GetRequiredService<IClubLink>().GetTokenAsync(ct));
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
    }

    public virtual async ValueTask DisposeAsync()
    {
        await Browser.DisposeAsync();
        Playwright.Dispose();
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_db); } catch (IOException) { }
        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }
        GC.SuppressFinalize(this);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AccessibilityAppCollection : ICollectionFixture<AccessibilityApp>
{
    public const string Name = "a11y-app";
}

/// <summary>
/// T078, FR-033: axe (WCAG 2.0, 2.1 and 2.2, levels A and AA) finds no violation on any page, at a desktop and a phone
/// width: the public pages signed out, every member, organiser and System admin page signed in as the organiser.
/// </summary>
[Collection(AccessibilityAppCollection.Name)]
[Trait("Category", "E2E")]
public class AccessibilityTests(AccessibilityApp app)
{
    private static readonly AxeRunOptions Wcag = new()
    {
        RunOnly = new RunOnlyOptions { Type = "tag", Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"] },
    };

    /// <summary>The public pages, opened signed out; ResponsiveGuardTests checks the same list.</summary>
    internal static readonly string[] PublicPaths = ["/", "/notice/invite-invalid", "/not-found", "/no-such-page", "/sign-in", "{link}", "{night}", "{picks}"];

    /// <summary>Every member, organiser and System admin page, opened signed in; ResponsiveGuardTests checks the same list.</summary>
    internal static readonly string[] SignedInPaths = [
        "/","/me", "/me/ai-assistant", "/me/channels", "/me/emails", "/me/notifications", "/collection", "/host-call",
        "/past-nights", "/past-nights/{past}", "/stats", "{link}", "{night}", "{night}/tables", "{picks}",
        "/organiser", "/organiser/audit", "/organiser/build-tables", "/organiser/club", "/organiser/members",
        "/organiser/nights", "/organiser/nights/new", "/organiser/nights/{id}/policies", "/organiser/nights/{id}/print",
        "/organiser/policies", "/organiser/seating", "/organiser/series", "/organiser/series/{series}/policies",
        "/admin/backups", "/admin/email", "/admin/export", "/admin/import", "/admin/people", "/admin/theme",
    ];

    public static TheoryData<string, bool> PublicPages => Sizes(PublicPaths);

    public static TheoryData<string, bool> SignedInPages => Sizes(SignedInPaths);

    private static TheoryData<string, bool> Sizes(string[] paths)
    {
        var data = new TheoryData<string, bool>();
        foreach (var path in paths)
        {
            data.Add(path, false);
            data.Add(path, true);
        }

        return data;
    }

    private string Resolve(string path) => Resolve(app, path);

    /// <summary>A listed path with the scenario club's link, night, name-only member, past night and series filled in.</summary>
    internal static string Resolve(AccessibilityApp app, string path) => path
        .Replace("{picks}", $"/n/{app.Link}/nights/{app.Night.Value}/picks/{app.NameOnly.Value}")
        .Replace("{night}", $"/n/{app.Link}/nights/{app.Night.Value}")
        .Replace("{link}", $"/n/{app.Link}")
        .Replace("{past}", app.PastNight.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))
        .Replace("{id}", app.Night.Value.ToString())
        .Replace("{series}", app.Series?.ToString() ?? throw new InvalidOperationException("The scenario night has no series."));

    private async Task<IPage> NewPageAsync(bool phone) =>
        await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();

    internal static async Task NoViolationsAsync(IPage page, string path)
    {
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Assertions.Expect(page.Locator("h1").First).ToBeAttachedAsync();
        // Wait for the live connection where the page has one, so axe sees the page as a person uses it.
        if (await page.Locator("[data-live]").CountAsync() > 0)
        {
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        }

        static string Describe(AxeResultItem v) =>
            $"{v.Id} ({v.Impact}): {v.Help} -> {string.Join(" | ", v.Nodes.Take(3).Select(n => n.Html + " [" + string.Join("; ", n.Any.Select(c => c.Message)) + "]"))}";
        // Every page passes in both club themes: the club's own (neutral in the scenario) and the dark ssbg theme.
        foreach (var theme in new[] { "neutral", "ssbg" })
        {
            await page.EvaluateAsync("t => document.documentElement.setAttribute('data-theme', t)", theme);
            var result = await page.RunAxe(Wcag);
            var where = $"{path} at {page.ViewportSize?.Width}px in the {theme} theme";
            Assert.True(result.Violations.Length == 0, $"{where}:{Environment.NewLine}{string.Join(Environment.NewLine, result.Violations.Select(Describe))}");
        }
    }

    [Theory]
    [Trait("Category", "E2E")]
    [MemberData(nameof(PublicPages))]
    public async Task Every_public_page_signed_out_has_no_axe_violations(string path, bool phone)
    {
        var page = await NewPageAsync(phone);
        await page.GotoAsync(app.BaseUrl + Resolve(path));
        await NoViolationsAsync(page, path);
    }

    [Theory]
    [Trait("Category", "E2E")]
    [MemberData(nameof(SignedInPages))]
    public async Task Every_page_signed_in_as_an_organiser_and_System_admin_has_no_axe_violations(string path, bool phone)
    {
        var page = await NewPageAsync(phone);
        await page.GotoAsync(app.BaseUrl + "/sign-in");
        await page.GetByRole(AriaRole.Button, new() { Name = app.Organiser, Exact = true }).First.ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        await page.GotoAsync(app.BaseUrl + Resolve(path));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Not for you" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Sign in first" })).ToHaveCountAsync(0);
        await NoViolationsAsync(page, path);
    }
}
