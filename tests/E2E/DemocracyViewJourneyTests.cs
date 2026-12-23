using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Choose and switch view (#113, quickstart S6-S7): the view line "Sheet view | Night page" switches a Democracy night
/// between its two views, a member's choice on My account decides how their nights open, and with the club's view
/// switch off the line is on neither view. This app's club opens nights on the Night page (RunningApp).
/// </summary>
[Collection(AppCollection.Name)]
public class DemocracyViewJourneyTests(RunningApp app)
{
    private async Task<IPage> PageAsync(bool phone) => await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();

    private static Task LiveAsync(IPage page) => Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_visitor_switches_between_the_Night_page_and_Sheet_view_with_the_view_line(bool phone)
    {
        var page = await PageAsync(phone);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await LiveAsync(page);

        var line = page.Locator("[data-view-line]");
        await Assertions.Expect(line).ToContainTextAsync("Democracy night · view");
        await Assertions.Expect(line.GetByRole(AriaRole.Button, new() { Name = "Night page" })).ToHaveAttributeAsync("aria-current", "page");
        // The line says only what its board draws; a visitor's choice still lasts for this visit alone (below).
        await Assertions.Expect(page.GetByText("until you give your name")).ToHaveCountAsync(0);

        // The switch back to Sheet view always asks (FR-007); "Just switch" needs no name.
        await line.GetByRole(AriaRole.Button, new() { Name = "Sheet view" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Just switch" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        Assert.Contains("view=whole-night", page.Url, StringComparison.Ordinal);
        await Assertions.Expect(page.Locator("[data-view-line]").GetByRole(AriaRole.Link, new() { Name = "Sheet view" })).ToHaveAttributeAsync("aria-current", "page");

        // Not remembered: a new visit opens in the club's Default view (the Night page here), not the Sheet view just chosen.
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await LiveAsync(page);
        await Assertions.Expect(page.Locator("[data-sheet]")).ToHaveCountAsync(0);

        await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
        await Assertions.Expect(page.Locator("[data-sheet-live=true]")).ToBeAttachedAsync();
        await page.Locator("[data-view-line]").GetByRole(AriaRole.Button, new() { Name = "Night page" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-sheet]")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_members_Democracy_view_on_My_account_decides_how_their_nights_open()
    {
        var page = await PageAsync(phone: false);
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await LiveAsync(page);

        try
        {
            // Saved with the rest of My account from the page-wide save bar (#101, board S1).
            var democracy = page.Locator("section[aria-labelledby=democracy]");
            await Assertions.Expect(democracy).ToContainTextAsync("Democracy nights open in");
            await democracy.GetByLabel("Sheet view").CheckAsync();
            await SaveFromBarAsync(page);

            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
        }
        finally
        {
            await page.GotoAsync(app.BaseUrl + "/me");
            await LiveAsync(page);
            var democracy = page.Locator("section[aria-labelledby=democracy]");
            await democracy.GetByLabel("Night page").CheckAsync();
            await SaveFromBarAsync(page);
        }
    }

    private static async Task SaveFromBarAsync(IPage page)
    {
        var bar = page.GetByRole(AriaRole.Region, new() { Name = "Unsaved changes" });
        await Assertions.Expect(bar).ToContainTextAsync("1 unsaved change");
        await bar.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Assertions.Expect(bar).ToContainTextAsync("Saved ✓");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task With_the_view_switch_off_the_view_line_is_on_neither_view(bool phone)
    {
        await SwitchAsync(false);
        try
        {
            var page = await PageAsync(phone);
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await LiveAsync(page);
            await Assertions.Expect(page.Locator("[data-view-line]")).ToHaveCountAsync(0);

            await page.GotoAsync(app.BaseUrl + app.NightPath + "?view=whole-night");
            await Assertions.Expect(page.Locator("[data-sheet]")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("[data-view-line]")).ToHaveCountAsync(0);
        }
        finally
        {
            await SwitchAsync(true);
        }
    }

    private async Task SwitchAsync(bool on)
    {
        using var scope = app.Services.CreateScope();
        var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(default))[0];
        var set = await scope.ServiceProvider.GetRequiredService<IChangeClubSettings>()
            .ChangeAsync(new ClubSettingsChange(OfferNightPresentationChoice: on, NightPresentation: NightPresentation.Guided), organiser, default);
        Assert.True(set.IsSuccess, set.Refusal?.Message);
    }
}
