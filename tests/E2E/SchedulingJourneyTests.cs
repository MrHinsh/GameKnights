using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The app on a fresh database with no sample club: one organiser, set up as first-run setup does, and
/// nothing else. No game night exists until the organiser makes one (FR-008).
/// </summary>
public sealed class FreshApp : IAsyncLifetime, ISharedBrowser
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-fresh-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public string BaseUrl { get; private set; } = "";
    public PersonId Organiser { get; private set; }
    public IServiceProvider Services => _factory.Services;
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Seed:SampleClub", "false")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var person = await sp.GetRequiredService<ISignIn>().SignInAsync(DevelopmentSignIn.Provider, "olive@example.test", SignInEmail.Verified("olive@example.test"), "Olive Organiser", default);
            Organiser = person.Value!.Id;
            sp.GetRequiredService<DevAccounts>().All.Add(Organiser);
            await sp.GetRequiredService<ISetUpTheClub>().SetUpAsync(Organiser, new ClubSettingsChange(Name: "Fresh Club", Venue: "The Fresh Hall"), default);
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
    }

    public string ClubLinkPath()
    {
        using var scope = _factory.Services.CreateScope();
        return "/n/" + Uri.EscapeDataString(scope.ServiceProvider.GetRequiredService<IClubLink>().GetTokenAsync(default).GetAwaiter().GetResult());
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
public sealed class FreshAppCollection : ICollectionFixture<FreshApp>
{
    public const string Name = "fresh-app";
}

/// <summary>
/// FR-008 to FR-011 on the screens (design boards 11 to 15): an organiser on an empty club creates the
/// first night, attendees use it through the club link, and the organiser runs the phases by hand; a
/// series opens its next night, a date is skipped, and phases are extended and reopened.
/// </summary>
[Collection(FreshAppCollection.Name)]
public class SchedulingJourneyTests(FreshApp app)
{
    private static DateOnly NextMonday(int atLeastDays)
    {
        var d = DateOnly.FromDateTime(DateTime.Today).AddDays(atLeastDays);
        while (d.DayOfWeek != DayOfWeek.Monday)
        {
            d = d.AddDays(1);
        }

        return d;
    }

    private async Task<IPage> SignedInOrganiserAsync(string path)
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = "Olive Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Olive Organiser" })).ToBeVisibleAsync();
        return page;
    }

    private static ILocator Phase(IPage page, string name) => page.Locator(".phase-row").Filter(new() { HasText = name });

    [Fact]
    public async Task An_organiser_creates_the_first_night_an_attendee_registers_and_votes_and_the_organiser_closes_voting_by_hand()
    {
        var date = NextMonday(14);
        var organiser = await SignedInOrganiserAsync("/organiser");

        // No night yet: the dashboard offers to create the first one.
        await organiser.GetByRole(AriaRole.Link, new() { Name = "Create the first game night" }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Heading, new() { Name = "New night" })).ToBeVisibleAsync();
        await Assertions.Expect(organiser.Locator("[data-live=true]")).ToBeAttachedAsync();
        await organiser.GetByLabel("Name").FillAsync("First night");
        await organiser.GetByLabel("Date", new() { Exact = true }).FillAsync(date.ToString("yyyy-MM-dd"));
        // The club has no usual start time: the night needs one before it can be created.
        await Assertions.Expect(organiser.GetByRole(AriaRole.Button, new() { Name = "Create night" })).ToBeDisabledAsync();
        await organiser.GetByLabel("Starts").FillAsync("19:00");
        // Wait until the form has the start time (the button turns on) before pressing it, or the press can be lost.
        await Assertions.Expect(organiser.GetByRole(AriaRole.Button, new() { Name = "Create night" })).ToBeEnabledAsync();
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Create night" }).ClickAsync();
        await Assertions.Expect(organiser.GetByRole(AriaRole.Heading, new() { Name = "New night" })).ToHaveCountAsync(0, new() { Timeout = 15000 });

        // Night control: the host call is open until the organiser closes it; nobody is turned away.
        await SeriesJourneyTests.PhasesSetUpAsync(organiser);
        await Assertions.Expect(organiser.GetByRole(AriaRole.Heading, new() { Name = date.ToString("dddd d MMMM") })).ToBeVisibleAsync();
        await Assertions.Expect(Phase(organiser, "Host call")).ToContainTextAsync("Open until you close it");
        await Assertions.Expect(Phase(organiser, "Voting")).ToContainTextAsync("Opens when the phase before it closes");
        // Two phases only: voting is how people sign up.
        await Assertions.Expect(organiser.Locator(".phase-row")).ToHaveCountAsync(2);

        // A game is offered (the host call itself is covered by the host call journeys).
        var night = await OnlyNightAsync();
        using (var scope = app.Services.CreateScope())
        {
            var game = await scope.ServiceProvider.GetRequiredService<IFindAGame>().GetOrFetchAsync(266192, TestContext.Current.CancellationToken);
            await scope.ServiceProvider.GetRequiredService<INominate>().NominateAsync(new NominateRequest(night, game.Value!.Id, true, null, null), app.Organiser, app.Organiser, Channel.SignedIn, TestContext.Current.CancellationToken);
        }

        // The club link shows the night; an attendee adds their name.
        var attendee = await (await app.Browser.NewContextAsync()).NewPageAsync();
        // The Night page itself: a Democracy night opens in Sheet view by default (#113).
        await attendee.GotoAsync(app.BaseUrl + app.ClubLinkPath() + "/nights/" + night.Value + "?view=guided");
        await Assertions.Expect(attendee.Locator("[data-live=true]")).ToBeAttachedAsync();
        await JoinStep.AddNameAsync(attendee, "Quinn");
        // Hosts are still offering games: there is nothing to pick yet.
        var pick = attendee.Locator(".np-hero").GetByRole(AriaRole.Link, new() { Name = "Pick your games →" });
        await Assertions.Expect(pick).ToHaveCountAsync(0);

        // The organiser closes the host call by hand: voting opens.
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Close now: host call" }).ClickAsync();
        await Assertions.Expect(Phase(organiser, "Voting")).ToContainTextAsync("Open until you close it");
        // The board's words, never the code name ("HostCall closed.").
        await Assertions.Expect(organiser.Locator(".sr-status")).ToHaveTextAsync("Host call closed.");

        // The open page offers it as soon as picking opens.
        await pick.ClickAsync();
        await Assertions.Expect(attendee.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
        await Assertions.Expect(attendee.Locator("[data-live=true]")).ToBeAttachedAsync();
        var edit = attendee.GetByRole(AriaRole.Button, new() { Name = "Edit Quinn's picks" });
        // Wait until the picks area has rendered (either the edit button or the ballot) before choosing.
        var first = attendee.GetByRole(AriaRole.Button, new() { Name = "Pick: Wingspan" });
        await Assertions.Expect(edit.Or(first).First).ToBeVisibleAsync();
        if (await edit.CountAsync() > 0)
        {
            await edit.ClickAsync();
        }

        await first.ClickAsync();
        await JoinStep.SavedAndBackAsync(attendee);
        await Assertions.Expect(attendee.GetByText("Quinn's picks saved.")).ToBeAttachedAsync();

        // The organiser closes voting by hand.
        await organiser.ReloadAsync();
        await Assertions.Expect(organiser.Locator("[data-live=true]")).ToBeAttachedAsync();
        // The organiser who nominated is signed up too, their game their default pick (NM-9): 2 of 2.
        await Assertions.Expect(Phase(organiser, "Voting")).ToContainTextAsync("2 of 2 have picked");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Close now: voting" }).ClickAsync();
        await Assertions.Expect(Phase(organiser, "Voting")).ToContainTextAsync("Closed");
        await Assertions.Expect(organiser.GetByRole(AriaRole.Button, new() { Name = "Reopen voting" })).ToBeVisibleAsync();
        // The nights list says voting has closed, not "Not open yet" (the side list's status for a series night).
        var status = await organiser.EvaluateAsync<string>("async id => (await (await fetch('/api/night-control')).json()).nights.find(n => n.id === id).status", night.Value.ToString());
        Assert.Equal("Voting closed", status);

        // The night is cancelled at the end so the next test starts from no open night of its own.
        using (var scope = app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>().CancelAsync(night, app.Organiser, TestContext.Current.CancellationToken);
        }
    }

    private async Task<GameNightId> OnlyNightAsync()
    {
        using var scope = app.Services.CreateScope();
        var upcoming = await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetUpcomingAsync(default);
        return upcoming.Single(n => n.SeriesId is null).Id;
    }
}

/// <summary>FR-008 to FR-010 on the screens, in the sample club: a series opens its next night, a date is skipped, and a phase is extended, closed and reopened.</summary>
[Collection(AppCollection.Name)]
public class SeriesJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_sets_up_a_series_skips_a_date_and_extends_and_reopens_a_phase()
    {
        var first = NextWednesday();
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/series");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        try
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "New series" }).ClickAsync();
            await page.Locator("#sname").FillAsync("Wednesday games");
            await page.Locator("#son").SelectOptionAsync("Wednesday");
            // No built-in start time (Q4, 2026-12-10): the organiser sets it.
            await page.GetByLabel("Starts").FillAsync("19:00");
            await page.GetByLabel("First night").FillAsync(first.ToString("yyyy-MM-dd"));
            await Assertions.Expect(page.GetByText("every Wednesday from")).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

            var row = page.GetByRole(AriaRole.Row).Filter(new() { HasText = "Wednesday games" });
            await Assertions.Expect(row).ToContainTextAsync(first.ToString("dddd d MMMM"));

            // Skip the first date: that night is cancelled and the next Monday opens.
            await page.GetByLabel("Skip a date").FillAsync(first.ToString("yyyy-MM-dd"));
            await page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator(".chip")).ToContainTextAsync(first.ToString("dddd d MMMM"));
            await Assertions.Expect(row).ToContainTextAsync(first.AddDays(7).ToString("dddd d MMMM"));

            // Night control lists the skipped date and the next night.
            await page.GotoAsync(app.BaseUrl + "/organiser/nights");
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            var list = page.GetByRole(AriaRole.Navigation, new() { Name = "Upcoming nights" });
            await Assertions.Expect(list).ToContainTextAsync("Skipped");
            await list.GetByRole(AriaRole.Link).Filter(new() { HasText = first.AddDays(7).ToString("ddd d MMM") }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = first.AddDays(7).ToString("dddd d MMMM") })).ToBeVisibleAsync();

            // Extend the host call to a set time, then close it and reopen it.
            await PhasesSetUpAsync(page);
            await page.GetByRole(AriaRole.Button, new() { Name = "Extend host call" }).ClickAsync();
            var until = first.AddDays(3).ToDateTime(new TimeOnly(21, 0));
            await page.GetByLabel("New close").FillAsync(until.ToString("yyyy-MM-ddTHH:mm"));
            await page.GetByRole(AriaRole.Button, new() { Name = "Save new time" }).ClickAsync();
            await Assertions.Expect(Phase(page, "Host call")).ToContainTextAsync($"Closes {until:dddd d MMM}, 21:00");
            await Assertions.Expect(Phase(page, "Voting")).ToContainTextAsync($"Opens {until:dddd d MMM}, 21:00");

            await page.GetByRole(AriaRole.Button, new() { Name = "Close now: host call" }).ClickAsync();
            await Assertions.Expect(Phase(page, "Host call")).ToContainTextAsync("Closed");
            await page.GetByRole(AriaRole.Button, new() { Name = "Reopen host call" }).ClickAsync();
            await Assertions.Expect(Phase(page, "Host call")).ToContainTextAsync("Open until you close it");
        }
        finally
        {
            // Put the sample club back even when a step fails: end the series and cancel its nights.
            using var scope = app.Services.CreateScope();
            var ct = CancellationToken.None;
            var schedule = scope.ServiceProvider.GetRequiredService<IScheduleNights>();
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            if ((await schedule.ListSeriesAsync(organiser, ct)).Value?.SingleOrDefault(s => s.Name == "Wednesday games") is { } mine)
            {
                await schedule.EndSeriesAsync(mine.Id, organiser, ct);
                foreach (var n in (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(ct)).Where(n => n.SeriesId == mine.Id))
                {
                    await schedule.CancelAsync(n.Id, organiser, ct);
                }
            }
        }
    }

    /// <summary>A new night's phases are set up from its GameNightOpened event, a moment after it opens.</summary>
    internal static async Task PhasesSetUpAsync(IPage page)
    {
        for (var i = 0; i < 40 && await page.Locator(".phase-row[aria-label='Host call']").CountAsync() == 0; i++)
        {
            await page.WaitForTimeoutAsync(250);
            await page.ReloadAsync();
        }

        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
    }

    private static DateOnly NextWednesday()
    {
        var d = DateOnly.FromDateTime(DateTime.Today).AddDays(7);
        while (d.DayOfWeek != DayOfWeek.Wednesday)
        {
            d = d.AddDays(1);
        }

        return d;
    }

    private static ILocator Phase(IPage page, string name) => page.Locator(".phase-row").Filter(new() { HasText = name });
}
