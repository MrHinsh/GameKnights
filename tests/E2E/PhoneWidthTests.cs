using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Pages fit a phone: no page is wider than the screen at 375px (hand test of 445c13e: /organiser/series was
/// 388px wide and /admin/import 422px, from its file input). On its own club.
/// </summary>
public class PhoneWidthTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Theory]
    [InlineData("/organiser/series", true, 375)]
    [InlineData("/admin/import", true, 375)]
    [InlineData("/organiser/series", false, 375)]
    [InlineData("/admin/import", false, 375)]
    // Hand test of #52 on the deployed site: the phase schedule on Club settings and the Stats charts ran off a phone.
    [InlineData("/organiser/club", true, 375)]
    [InlineData("/organiser/club", true, 320)]
    [InlineData("/stats", true, 320)]
    public async Task The_page_is_no_wider_than_a_phone(string path, bool mobile, int width)
    {
        var page = await PhoneOrganiserAtAsync(app, path, width, mobile);
        if (path == "/organiser/series")
        {
            // The series form, with its date and time fields, as an organiser fills it in.
            await page.GetByRole(AriaRole.Button, new() { Name = "New series" }).ClickAsync();
            await Assertions.Expect(page.GetByLabel("First night")).ToBeVisibleAsync();
        }

        var (scroll, widest) = await WidthAsync(page);
        Assert.True(scroll <= width && widest.Length == 0, $"{path} is {scroll}px wide at {width}px; widest element: {widest}; text spilling: {(scroll > width ? await SpillsAsync(page) : "")}.");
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

    /// <summary>Elements whose text spills past their own box: why a page is wide when no element is.</summary>
    internal static Task<string> SpillsAsync(IPage page) =>
        page.EvaluateAsync<string>("""
            () => [...document.querySelectorAll('body *')]
                .filter(e => e.scrollWidth > e.clientWidth + 0.5 && getComputedStyle(e).overflowX === 'visible')
                .map(e => `${e.tagName.toLowerCase()}.${[...e.classList].join('.')} text spills ${e.scrollWidth - e.clientWidth}px`)
                .slice(-5).join(' | ')
            """);
}
