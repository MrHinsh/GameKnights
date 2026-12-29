using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Policies (board 18, T222) on a desktop and a phone: the club's policies grouped as drawn with one Save and
/// Cancel and Manage pairs expanding in place; a night's policies changed after it opened apply to it, and a
/// later club change leaves it as it is. Set ORG_SHOTS to a folder to keep screenshots.
/// </summary>
public class PoliciesBoardTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Club_policies_show_as_drawn(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await page.SetViewportSizeAsync(width, height);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Club policies");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Keep apart", Level = 2 })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("Fairness")).ToHaveCountAsync(0);

        var manage = page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex(@"^Manage pairs \(\d+\)$") });
        await manage.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Keep apart" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Members" }).Last).ToHaveAttributeAsync("href", "/organiser/members");

        // Board S1: no Save at the end; the save bar is the only Save, hidden until something changes.
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" })).ToBeHiddenAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToHaveCountAsync(0);

        var wider = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > window.innerWidth + 1");
        Assert.False(wider, "The page scrolls sideways.");
        await Shot(page, $"policies-{width}.png");
    }

    [Theory]
    [InlineData("/organiser/policies")]
    [InlineData("night")]
    public async Task A_weight_limit_changed_while_its_policy_is_off_is_saved(string where)
    {
        var path = where;
        if (where is "night" or "series")
        {
            using var scope = app.Services.CreateScope();
            var upcoming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct);
            path = where == "night" ? $"/organiser/nights/{upcoming[1].Id.Value}/policies" : $"/organiser/series/{upcoming.First(n => n.SeriesId is not null).SeriesId}/policies";
        }

        var page = await app.OrganiserAtAsync(path, path);
        var heavy = page.GetByLabel("Newcomers off heavy games", new() { Exact = false }).First;
        await heavy.SetCheckedAsync(false);
        var limit = page.GetByLabel("Weight limit (BGG)");
        await limit.FillAsync(where == "night" ? "3.1" : "3.6");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Policies saved.");

        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Weight limit (BGG)")).ToHaveValueAsync(where == "night" ? "3.1" : "3.6");
        await Assertions.Expect(page.GetByLabel("Newcomers off heavy games", new() { Exact = false }).First).Not.ToBeCheckedAsync();
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_nights_own_change_applies_after_it_opens_and_a_later_club_change_leaves_it(int width, int height)
    {
        Guid night;
        using (var scope = app.Services.CreateScope())
        {
            night = (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct))[0].Id.Value;
        }

        // The club has Keep-apart on.
        var page = await app.OrganiserAtAsync("/organiser/policies", "/organiser/policies");
        await page.SetViewportSizeAsync(width, height);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        // Each change below differs from what is saved, so the save bar (board S1) always shows and Save always runs.
        var bar = page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        async Task SaveAsync()
        {
            await Assertions.Expect(bar).ToBeVisibleAsync();
            await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Policies saved.");
            await Assertions.Expect(bar).ToBeHiddenAsync();
        }

        var club = page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First;
        if (await club.IsCheckedAsync())
        {
            await club.SetCheckedAsync(false);
            await SaveAsync();
        }

        await club.SetCheckedAsync(true);
        await SaveAsync();

        // The organiser turns it off for the night: it applies, and is marked changed.
        await page.GotoAsync(new Uri(new Uri(page.Url), $"/organiser/nights/{night}/policies").ToString()); await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("policies");
        var forNight = page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First;
        if (!await forNight.IsCheckedAsync())
        {
            await forNight.SetCheckedAsync(true);
            await SaveAsync();
        }

        await forNight.SetCheckedAsync(false);
        await SaveAsync();
        await page.ReloadAsync(); await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First).Not.ToBeCheckedAsync();
        await Assertions.Expect(page.Locator(".pol-changed").First).ToBeVisibleAsync();
        await Shot(page, $"policies-night-{width}.png");

        // A later club change leaves the night as it is.
        await page.GotoAsync(new Uri(new Uri(page.Url), "/organiser/policies").ToString()); await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First.SetCheckedAsync(false);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Policies saved.");
        await page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First.SetCheckedAsync(true);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Policies saved.");
        await page.GotoAsync(new Uri(new Uri(page.Url), $"/organiser/nights/{night}/policies").ToString()); await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First).Not.ToBeCheckedAsync();
    }

    /// <summary>#45: the answer to a save doesn't say which series or night it was, so the page keeps the name it has.</summary>
    [Theory]
    [InlineData("series")]
    [InlineData("night")]
    public async Task The_heading_still_names_the_series_or_night_after_a_save(string where)
    {
        string path, name;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            if (where == "series")
            {
                var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
                var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(40);
                var made = await sp.GetRequiredService<IScheduleNights>().CreateSeriesAsync(
                    new SeriesRequest("Heavy games", first.DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(22, 0), null, null, first, null, null), organiser, Ct);
                (path, name) = ($"/organiser/series/{made.Value!.Id}/policies", "Heavy games");
            }
            else
            {
                var night = (await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct))[0];
                (path, name) = ($"/organiser/nights/{night.Id.Value}/policies", night.Date.ToString("dddd d MMMM", System.Globalization.CultureInfo.GetCultureInfo("en-GB")));
            }
        }

        var page = await app.OrganiserAtAsync(path, path);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var heading = page.GetByRole(AriaRole.Heading, new() { Level = 1 });
        await Assertions.Expect(heading).ToContainTextAsync(name);
        var shown = await heading.InnerTextAsync();

        var policy = page.GetByLabel("Newcomers off heavy games", new() { Exact = false }).First;
        await policy.SetCheckedAsync(!await policy.IsCheckedAsync());
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Policies saved.");
        await Assertions.Expect(heading).ToHaveTextAsync(shown);
    }

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }
}
