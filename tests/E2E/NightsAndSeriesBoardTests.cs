using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Boards 12 to 15, Nights and series (organiser): the series list and editor, the one-off night form, and
/// night control, on a desktop and on a phone, where night control picks the night from a list box.
/// </summary>
[Collection(AppCollection.Name)]
public class NightsAndSeriesBoardTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900, "series-1280.png")]
    [InlineData(375, 812, "series-375.png")]
    public async Task Series_page_shows_the_board_layout(int width, int height, string shot)
    {
        var page = await OrganiserAsync("/organiser/series", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your series" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "New series" }).ClickAsync();
        var repeats = page.GetByLabel("Repeats");
        await Assertions.Expect(repeats.Locator("option")).ToHaveTextAsync(["Every week", "Every other week", "Monthly, on a weekday"]);
        await Assertions.Expect(page.GetByLabel(new System.Text.RegularExpressions.Regex("^(Attendee|Participant) limit"))).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Phase schedule" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel(new System.Text.RegularExpressions.Regex("^Use the club defaults"))).ToBeCheckedAsync();

        // A monthly series: the second Wednesday of each month, a few months on (a different month per width).
        var month = DateTime.Today.AddMonths(width < 640 ? 6 : 5);
        var first = new DateOnly(month.Year, month.Month, 1);
        while (first.DayOfWeek != DayOfWeek.Wednesday)
        {
            first = first.AddDays(1);
        }

        first = first.AddDays(7);
        var name = $"Second Wednesday {width}";
        try
        {
            await page.Locator("#sname").FillAsync(name);
            await repeats.SelectOptionAsync("monthly");
            await page.Locator("#sweek").SelectOptionAsync("2");
            await page.Locator("#son").SelectOptionAsync("Wednesday");
            await page.Locator("#sstart").FillAsync("19:00");
            await page.Locator("#sfirst").FillAsync(first.ToString("yyyy-MM-dd"));
            await Assertions.Expect(page.Locator(".plain")).ToContainTextAsync("the second Wednesday of each month");
            // Under a full run the page can still be busy from the date it just took: wait until Save can be pressed.
            var save = page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });
            await Assertions.Expect(save).ToBeEnabledAsync(new() { Timeout = 15000 });
            await save.ScrollIntoViewIfNeededAsync();
            await save.ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = $"Edit: {name}" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Row, new() { Name = name })).ToContainTextAsync("Second Wednesday of each month");

            // Skip the first night with a reason: the chip shows it as drawn.
            await page.GetByLabel("Skip a date").FillAsync(first.ToString("yyyy-MM-dd"));
            await page.GetByLabel("Reason").FillAsync("Christmas week");
            var add = page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true });
            await Assertions.Expect(add).ToBeEnabledAsync(new() { Timeout = 15000 });
            await add.ClickAsync();
            await Assertions.Expect(page.Locator(".chip").Filter(new() { HasText = first.ToString("dddd d MMMM") }))
                .ToContainTextAsync($"{first:dddd d MMMM} (Christmas week)");

            await ShotAsync(page, shot);

            // The series list, with its table, fits the screen: the hidden "Actions" header stays inside the table's
            // scroll box (retest of 0.0.357: 415px wide at 375).
            await page.GotoAsync(app.BaseUrl + "/organiser/series");
            await Assertions.Expect(page.GetByRole(AriaRole.Row, new() { Name = name })).ToBeVisibleAsync();
            // The row shows before the page is live, and a press before then is lost.
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            var scrollWidth = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
            Assert.True(scrollWidth <= width, $"/organiser/series is {scrollWidth}px wide at {width}px.");

            // Ending a series is confirmed inline; "Keep it" leaves it running (retest of 0.0.357).
            await page.GetByRole(AriaRole.Button, new() { Name = $"Edit {name}" }).ClickAsync();
            // Under a full run the editor can still be busy loading the series: wait until End can be pressed.
            var end = page.GetByRole(AriaRole.Button, new() { Name = "End this series", Exact = true });
            await Assertions.Expect(end).ToBeEnabledAsync(new() { Timeout = 15000 });
            await end.ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Yes, end this series" })).ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Keep it" }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Yes, end this series" })).ToHaveCountAsync(0);
            await Assertions.Expect(page.GetByRole(AriaRole.Row, new() { Name = name })).Not.ToContainTextAsync("(ended)");

            using var check = app.Services.CreateScope();
            var checkOrganiser = (await check.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(TestContext.Current.CancellationToken))[0];
            var saved = (await check.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>().ListSeriesAsync(checkOrganiser, TestContext.Current.CancellationToken)).Value!.Single(s => s.Name == name);
            Assert.Equal(2, saved.WeekOfMonth);
            Assert.Equal("Christmas week", Assert.Single(saved.Skips!).Reason);
        }
        finally
        {
            // Put the sample club back even when a step fails: end the series and cancel its open nights, so the
            // shared app's later journeys still see the sample club's two active nights.
            using var scope = app.Services.CreateScope();
            var ct = CancellationToken.None;
            var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var schedule = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>();
            if ((await schedule.ListSeriesAsync(organiser, ct)).Value?.SingleOrDefault(s => s.Name == name) is { } series)
            {
                await schedule.EndSeriesAsync(series.Id, organiser, ct);
                foreach (var night in (await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetUpcomingAsync(ct))
                             .Where(n => n.SeriesId == series.Id))
                {
                    await schedule.CancelAsync(night.Id, organiser, ct);
                }
            }
        }
    }

    /// <summary>
    /// Bug #51: saving a series on the Series screen keeps the selection mode, table building and table limit set
    /// through the API, though the screen does not show them.
    /// </summary>
    [Fact]
    public async Task Saving_a_series_on_the_screen_keeps_its_strategy_and_table_limit()
    {
        using var scope = app.Services.CreateScope();
        var ct = TestContext.Current.CancellationToken;
        var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var schedule = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>();
        var first = DateOnly.FromDateTime(DateTime.Today.AddMonths(8));
        const string name = "Bug 51 series";
        var created = await schedule.CreateSeriesAsync(new GameKnights.GameNights.Contracts.SeriesRequest(
            name, first.DayOfWeek, 1, new(19, 0), new(23, 0), null, null, first, null, null,
            SelectionMode: "Democracy", TableBuilding: "Borda", Tables: 3), organiser, ct);
        var id = created.Value!.Id;
        try
        {
            var page = await OrganiserAsync("/organiser/series", 1280, 900);
            await page.GetByRole(AriaRole.Button, new() { Name = $"Edit {name}" }).ClickAsync();
            await page.Locator("#sname").FillAsync(name + " renamed");
            var save = page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true });
            await Assertions.Expect(save).ToBeEnabledAsync(new() { Timeout = 15000 });
            await save.ScrollIntoViewIfNeededAsync();
            await save.ClickAsync();
            await Assertions.Expect(page.GetByText($"{name} renamed saved.")).ToBeVisibleAsync();

            // Read it back in a fresh scope, so nothing tracked from creating it is returned instead.
            using var after = app.Services.CreateScope();
            var series = (await after.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>()
                .ListSeriesAsync(organiser, ct)).Value!.Single(s => s.Id == id);
            Assert.Equal(name + " renamed", series.Name);
            Assert.Equal("Democracy", series.SelectionMode);
            Assert.Equal("Borda", series.TableBuilding);
            Assert.Equal(3, series.Tables);
        }
        finally
        {
            // Put the sample club back: end the series and cancel its open night.
            await schedule.EndSeriesAsync(id, organiser, ct);
            foreach (var night in (await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetUpcomingAsync(ct))
                         .Where(n => n.SeriesId == id))
            {
                await schedule.CancelAsync(night.Id, organiser, ct);
            }
        }
    }

    /// <summary>#51: the series pages sit under "Series" in the Organise line, as pages.md has it.</summary>
    [Fact]
    public async Task The_series_pages_show_Organise_Nights_and_series()
    {
        var page = await OrganiserAsync("/organiser/series", 1280, 900);
        await Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Organise › Series");

        using var scope = app.Services.CreateScope();
        var ct = TestContext.Current.CancellationToken;
        var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var schedule = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>();
        var first = DateOnly.FromDateTime(DateTime.Today.AddMonths(9));
        var id = (await schedule.CreateSeriesAsync(new GameKnights.GameNights.Contracts.SeriesRequest(
            "Bug 51 crumb series", first.DayOfWeek, 1, new(19, 0), new(23, 0), null, null, first, null, null), organiser, ct)).Value!.Id;
        try
        {
            await page.GotoAsync($"{app.BaseUrl}/organiser/series/{id}/policies");
            await Assertions.Expect(page.Locator(".crumb")).ToHaveTextAsync("Organise › Series");
        }
        finally
        {
            // Put the sample club back: end the series and cancel its open night.
            await schedule.EndSeriesAsync(id, organiser, ct);
            foreach (var night in (await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetUpcomingAsync(ct))
                         .Where(n => n.SeriesId == id))
            {
                await schedule.CancelAsync(night.Id, organiser, ct);
            }
        }
    }

    /// <summary>#51: a signed-in member's own picks are headed "My picks" (MyPicks.html), never "You's picks".</summary>
    [Fact]
    public async Task A_members_own_picks_are_headed_My_picks()
    {
        // Dana has an account and has not signed up, so the app names them "You" on their own picks page.
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/collection");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        // A night of its own, so Dana has not signed up for it.
        using var scope = app.Services.CreateScope();
        var ct = TestContext.Current.CancellationToken;
        var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var schedule = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>();
        var night = (await schedule.CreateOneOffAsync(new GameKnights.GameNights.Contracts.OneOffNightRequest(
            DateOnly.FromDateTime(DateTime.Today.AddDays(43)), new(18, 0), null, "Bug 51 night", null, null), organiser, ct)).Value!;
        try
        {
            var path = $"{app.ClubLinkPath}/nights/{night.Id.Value}";
            var me = await page.EvaluateAsync<string>($"async () => (await (await fetch('/api{path}')).json()).signedInAs");
            await page.GotoAsync($"{app.BaseUrl}{path}/picks/{me}");
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("My picks");
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).Not.ToContainTextAsync("You's");
            await Assertions.Expect(page).ToHaveTitleAsync("My picks");
        }
        finally
        {
            // Put the sample club back.
            await schedule.CancelAsync(night.Id, organiser, ct);
        }
    }

    /// <summary>"Empty means no limit." (NewNight.dc.html): with a club limit of 9 the field starts at 9, and emptied the night has none (#113).</summary>
    [Fact]
    public async Task A_new_nights_limit_starts_as_the_clubs_and_emptied_there_is_none()
    {
        var page = await OrganiserAsync("/organiser/nights/new", 1280, 900);
        Task SetClubLimitAsync(int limit) => page.EvaluateAsync(
            "async limit => { const d = await (await fetch('/api/club/defaults')).json(); const r = await fetch('/api/club/defaults', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ ...d, capacity: limit }) }); if (!r.ok) throw new Error(await r.text()); }", limit);
        using var scope = app.Services.CreateScope();
        var nights = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>();
        var ct = CancellationToken.None;
        try
        {
            await SetClubLimitAsync(9);
            await page.ReloadAsync();
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
            var limit = page.GetByLabel("Participant limit", new() { Exact = true });
            await Assertions.Expect(limit).ToHaveValueAsync("9");
            await page.GetByLabel("Name (optional)", new() { Exact = true }).FillAsync("Open to all");
            await page.GetByLabel("Date", new() { Exact = true }).FillAsync(DateTime.Today.AddDays(45).ToString("yyyy-MM-dd"));
            await limit.FillAsync("");
            await page.GetByRole(AriaRole.Button, new() { Name = "Create night" }).ClickAsync();
            await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("night="));
            Assert.Null((await nights.GetUpcomingAsync(ct)).Single(n => n.Name == "Open to all").Capacity);
        }
        finally
        {
            await SetClubLimitAsync(0);
            var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var schedule = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>();
            foreach (var made in (await nights.GetUpcomingAsync(ct)).Where(n => n.Name == "Open to all"))
            {
                await schedule.CancelAsync(made.Id, organiser, ct);
            }
        }
    }

    [Theory]
    [InlineData(1280, 900, "oneoff-1280.png")]
    [InlineData(375, 812, "oneoff-375.png")]
    public async Task One_off_night_page_shows_the_board_layout(int width, int height, string shot)
    {
        var page = await OrganiserAsync("/organiser/nights/new", width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "The night" })).ToBeVisibleAsync();
        foreach (var label in new[] { "Name (optional)", "Date", "Starts", "Ends", "Venue" })
        {
            await Assertions.Expect(page.GetByLabel(label, new() { Exact = true })).ToBeVisibleAsync();
        }

        // The Participant limit as the board draws it (#113): it starts from the club's, which has none here.
        var limit = page.GetByLabel("Participant limit", new() { Exact = true });
        await Assertions.Expect(limit).ToHaveValueAsync("");
        await Assertions.Expect(page.GetByText("Empty means no limit. At the limit the night shows \"Full\" and offers \"+ Join the reserves\".")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Cancel" })).ToHaveAttributeAsync("href", "/organiser/nights");

        // Board 13: the night's selection mode and table building, from those the club offers, the club's default first chosen.
        var mode = page.GetByLabel("Selection mode", new() { Exact = true });
        var tables = page.GetByLabel("Table building", new() { Exact = true });
        await Assertions.Expect(mode.Locator("option").First).ToHaveTextAsync("Democracy: everyone ranks their top 3");
        await Assertions.Expect(tables.Locator("option").Nth(0)).ToHaveTextAsync("By hand");
        await Assertions.Expect(page.GetByText("Starts from the club's choice in Club settings: By hand.")).ToBeVisibleAsync();
        await Assertions.Expect(tables.Locator("option").Nth(1)).ToHaveTextAsync("Borda");
        await Assertions.Expect(tables).ToHaveValueAsync("ByHand");

        await page.GetByLabel("Name (optional)", new() { Exact = true }).FillAsync($"Festive games night {width}");
        await page.GetByLabel("Date", new() { Exact = true }).FillAsync(DateTime.Today.AddDays(width < 640 ? 40 : 41).ToString("yyyy-MM-dd"));
        await page.GetByLabel("Starts", new() { Exact = true }).FillAsync("18:00");
        await mode.SelectOptionAsync("Democracy");
        await tables.SelectOptionAsync("Borda");
        await Assertions.Expect(tables).ToHaveValueAsync("Borda");
        await limit.FillAsync("12");
        await ShotAsync(page, shot);

        // The night keeps both choices and the limit.
        using var scope = app.Services.CreateScope();
        var nights = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>();
        try
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Create night" }).ClickAsync();
            await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("night="));
            var id = Guid.Parse(page.Url[(page.Url.IndexOf("night=", StringComparison.Ordinal) + 6)..][..36]);
            var night = await nights.GetAsync(new GameKnights.SharedKernel.GameNightId(id), TestContext.Current.CancellationToken);
            Assert.Equal("Democracy", night!.SelectionMode);
            Assert.Equal("Borda", night.TableBuilding);
            Assert.Equal(12, night.Capacity);
        }
        finally
        {
            // Put the sample club back even when a step fails: cancel the night this test made, if it was made.
            var ct = CancellationToken.None;
            var organiser = (await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var schedule = scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>();
            foreach (var made in (await nights.GetUpcomingAsync(ct)).Where(n => n.Name == $"Festive games night {width}"))
            {
                await schedule.CancelAsync(made.Id, organiser, ct);
            }
        }
    }

    [Theory]
    [InlineData(1280, 900, "nightcontrol-1280.png")]
    [InlineData(375, 812, "nightcontrol-375.png")]
    public async Task Night_control_shows_the_board_layout(int width, int height, string shot)
    {
        var page = await OrganiserAsync("/organiser/nights", width, height);
        await SeriesJourneyTests.PhasesSetUpAsync(page);

        // "Participant" is the screens' word (FR-012), in the phone's and the desktop's help alike.
        await Assertions.Expect(page.Locator("p.help.nc-wide")).ToContainTextAsync("Participants see the change on the club link straight away.");
        await Assertions.Expect(page.Locator("body")).Not.ToContainTextAsync("ttendee");

        var phone = width < 640;
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Upcoming nights" })).ToBeVisibleAsync(new() { Visible = !phone });
        await Assertions.Expect(page.GetByLabel("Night", new() { Exact = true })).ToBeVisibleAsync(new() { Visible = phone });
        await Assertions.Expect(page.Locator(".phase-row[aria-label='Host call']")).ToBeVisibleAsync();

        // Moving asks for the date only once "Move" is chosen.
        await Assertions.Expect(page.GetByLabel("Move to")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = phone ? "Move night" : "Move to another date" }).ClickAsync();
        await Assertions.Expect(page.GetByLabel("Move to")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Keep the date" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = phone ? "Cancel night" : "Cancel this night" })).ToBeVisibleAsync();

        await ShotAsync(page, shot);
    }

    private async Task<IPage> OrganiserAsync(string path, int width, int height)
    {
        var options = width < 640
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height } };
        var page = await (await app.Browser.NewContextAsync(options)).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        return page;
    }

    private static async Task ShotAsync(IPage page, string shot)
    {
        // Nothing spills sideways on a phone.
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= window.innerWidth + 1"));

        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, shot), FullPage = true });
        }
    }
}
