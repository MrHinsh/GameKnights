using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Pages fit a phone: no page is wider than the screen at 375px (hand test of 445c13e: /organiser/series was
/// 388px wide and /admin/import 422px, from its file input). On its own club.
/// </summary>
public class PhoneWidthTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Theory]
    [InlineData("/organiser/series", true)]
    [InlineData("/admin/import", true)]
    [InlineData("/organiser/series", false)]
    [InlineData("/admin/import", false)]
    public async Task The_page_is_no_wider_than_a_375px_phone(string path, bool mobile)
    {
        var page = await PhoneOrganiserAtAsync(app, path, 375, mobile);
        if (path == "/organiser/series")
        {
            // The series form, with its date and time fields, as an organiser fills it in.
            await page.GetByRole(AriaRole.Button, new() { Name = "New series" }).ClickAsync();
            await Assertions.Expect(page.GetByLabel("First night")).ToBeVisibleAsync();
        }

        var (scroll, widest) = await WidthAsync(page);
        Assert.True(scroll <= 375 && widest.Length == 0, $"{path} is {scroll}px wide at 375px; widest element: {widest}.");
    }

    /// <summary>An organiser signed in on a phone (mobile emulation, so the page lays out as a phone does).</summary>
    internal static async Task<IPage> PhoneOrganiserAtAsync(OwnClubApp app, string path, int width, bool mobile = true)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 812 }, IsMobile = mobile, HasTouch = mobile })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex(System.Text.RegularExpressions.Regex.Escape(path) + "$"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        return page;
    }

    internal static async Task<(int Scroll, string Widest)> WidthAsync(IPage page)
    {
        var scroll = await page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
        var widest = await page.EvaluateAsync<string>("""
            () => [...document.querySelectorAll('body *')]
                .map(e => ({ e, r: e.getBoundingClientRect() }))
                .filter(x => x.r.right > window.innerWidth + 0.5)
                .map(x => `${x.e.tagName.toLowerCase()}.${[...x.e.classList].join('.')}#${x.e.id} right=${Math.round(x.r.right)}`)
                .slice(-5).join(' | ')
            """);
        return (scroll, widest);
    }
}
