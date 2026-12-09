using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The top bar on a phone (design board: Night control, phone): the organiser menu folds behind a Menu
/// button, and every item in it can be tapped and goes to its page. Moving between the night screens
/// (Night control, Series, One-off night) leaves the menu, the links and the browser's back working.
/// </summary>
[Collection(AppCollection.Name)]
public class PhoneMenuJourneyTests(RunningApp app)
{
    private static readonly (string Name, string Path, string Heading)[] Items =
    [
        ("Dashboard", "/organiser", ""),
        ("Seating", "/organiser/build-tables", ""),
        ("Members", "/organiser/members", "Members"),
        ("Nominate games", "/host-call", ""),
    ];

    private async Task<IPage> PhoneAsync(string who, string path)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 375, Height = 812 }, HasTouch = true, IsMobile = true })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = who }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sign out" })).ToBeVisibleAsync();
        return page;
    }

    private static ILocator Menu(IPage page) => page.GetByRole(AriaRole.Navigation, new() { Name = "Organiser" });

    private static async Task OpenMenuAndTapAsync(IPage page, string item)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Menu" }).TapAsync();
        var link = page.GetByRole(AriaRole.Navigation, new() { Name = "Organiser" }).GetByRole(AriaRole.Link, new() { Name = item, Exact = true });
        await Assertions.Expect(link).ToBeInViewportAsync();
        var box = await link.BoundingBoxAsync();
        Assert.True(box is { Height: >= 44 }, $"{item} is {box?.Height}px tall; a tap target needs 44px.");
        await link.TapAsync();
    }

    [Fact]
    public async Task On_a_phone_every_organiser_menu_item_can_be_tapped_and_goes_to_its_page()
    {
        var page = await PhoneAsync("Alex Organiser", "/organiser");

        // Folded away until the Menu button is tapped; the page itself never scrolls sideways.
        await Assertions.Expect(Menu(page)).ToBeHiddenAsync();
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));

        foreach (var (name, path, heading) in Items)
        {
            await OpenMenuAndTapAsync(page, name);
            await page.WaitForURLAsync(app.BaseUrl + path);
            if (heading != "")
            {
                await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
            }

            // The menu closes once an item is chosen.
            await Assertions.Expect(Menu(page)).ToBeHiddenAsync();
        }
    }

    [Fact]
    public async Task On_a_phone_someone_who_is_not_an_organiser_has_no_menu_or_dashboard_link_and_reaches_sign_out()
    {
        var page = await PhoneAsync("Dana Player", "/sign-in");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Menu" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Dashboard" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Sign out" })).ToBeInViewportAsync();
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"));
    }

    [Fact]
    public async Task After_series_and_then_one_off_night_the_menu_links_and_back_still_work()
    {
        var page = await PhoneAsync("Alex Organiser", "/organiser/nights");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "Series" }).TapAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Game night series" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await page.Locator(".page-head").GetByRole(AriaRole.Link, new() { Name = "One-off night" }).TapAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "One-off night" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // The form's fields sit under each other at their own height, not 12rem apart.
        var name = await page.GetByLabel("Name").BoundingBoxAsync();
        var date = await page.GetByLabel("Date", new() { Exact = true }).BoundingBoxAsync();
        Assert.True(date!.Y - name!.Y < 120, $"Name and Date are {date.Y - name.Y}px apart.");

        await OpenMenuAndTapAsync(page, "Members");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Members", Exact = true })).ToBeVisibleAsync();

        await page.GoBackAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "One-off night" })).ToBeVisibleAsync();
        await page.GoBackAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Game night series" })).ToBeVisibleAsync();

        await OpenMenuAndTapAsync(page, "Dashboard");
        await page.WaitForURLAsync(app.BaseUrl + "/organiser");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Night control" })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task On_a_phone_the_menu_is_the_designs_four_items_closed_until_tapped_and_the_button_closes_it_again()
    {
        var page = await PhoneAsync("Alex Organiser", "/organiser");
        var button = page.GetByRole(AriaRole.Button, new() { Name = "Menu" });
        var box = await button.BoundingBoxAsync();
        Assert.True(box is { Width: >= 44, Height: >= 44 }, $"The Menu button is {box?.Width}×{box?.Height}.");

        await Assertions.Expect(Menu(page)).ToBeHiddenAsync();
        await button.TapAsync();
        await Assertions.Expect(Menu(page)).ToBeVisibleAsync();
        await Assertions.Expect(Menu(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Dashboard", "Seating", "Members", "Nominate games"]);
        await button.TapAsync();
        await Assertions.Expect(Menu(page)).ToBeHiddenAsync();
    }

    [Fact]
    public async Task On_a_desktop_the_menu_is_the_designs_four_items_in_the_bar()
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Menu" })).ToBeHiddenAsync();
        await Assertions.Expect(Menu(page).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Dashboard", "Seating", "Members", "Nominate games"]);
    }
}
