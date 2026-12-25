using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A club visitor (by the club link, no account; docs/design-canvas/shared/Navigation.dc.html): the header is
/// Nights · Sign in on a desktop, the tabs Nights · Me on a phone with Sign in under Me, and Nights goes back from a
/// night to the club link's Nights list.
/// </summary>
[Collection(AppCollection.Name)]
public class VisitorNavigationTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_club_visitor_gets_back_from_a_night_to_the_Nights_list(int width, int height)
    {
        GameNightDto night;
        using (var scope = app.Services.CreateScope())
        {
            night = (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken))[0];
        }

        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + night.Id.Value);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        ILocator nights;
        if (width >= 768)
        {
            var header = page.Locator("header.topbar");
            await Assertions.Expect(header.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link)).ToHaveTextAsync(["Nights", "Collection"]);
            await Assertions.Expect(header.GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Tabs" })).ToBeHiddenAsync();
            nights = header.GetByRole(AriaRole.Link, new() { Name = "Nights", Exact = true });
        }
        else
        {
            var tabs = page.GetByRole(AriaRole.Navigation, new() { Name = "Tabs" });
            await Assertions.Expect(tabs.Locator("a, button")).ToHaveTextAsync(["Nights", "Me"]);
            await tabs.GetByRole(AriaRole.Button, new() { Name = "Me" }).ClickAsync();
            var me = page.GetByRole(AriaRole.Navigation, new() { Name = "Me" });
            await Assertions.Expect(me.GetByRole(AriaRole.Link)).ToHaveTextAsync(["Collection", "Sign in"]);
            await page.Keyboard.PressAsync("Escape");
            nights = tabs.GetByRole(AriaRole.Link, new() { Name = "Nights", Exact = true });
        }

        await nights.ClickAsync();
        await page.WaitForURLAsync(new Regex(Regex.Escape(app.ClubLinkPath) + "/?$"));
    }
}
