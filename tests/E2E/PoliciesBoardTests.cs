using GameKnights.GameNights.Contracts;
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
        var club = page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First;
        if (!await club.IsCheckedAsync())
        {
            await club.SetCheckedAsync(true);
            await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Policies saved.");
        }

        // The organiser turns it off for the night: it applies, and is marked changed.
        await page.GotoAsync(new Uri(new Uri(page.Url), $"/organiser/nights/{night}/policies").ToString()); await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("policies");
        var forNight = page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First;
        if (await forNight.IsCheckedAsync())
        {
            // The save bar shows only when there is something to save (board S1).
            await forNight.SetCheckedAsync(false);
            await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator(".sr-status")).ToContainTextAsync("Policies saved.");
            await page.WaitForFunctionAsync("() => !(history.state && history.state.gkSaveBarSentinel)");
        }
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
        // Spec 101: once clean, the save bar takes its history entry off (history.back); let that settle before leaving.
        await page.WaitForFunctionAsync("() => !(history.state && history.state.gkSaveBarSentinel)");
        await page.GotoAsync(new Uri(new Uri(page.Url), $"/organiser/nights/{night}/policies").ToString()); await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByLabel("Keep-apart pairs", new() { Exact = false }).First).Not.ToBeCheckedAsync();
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
