using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The shared layout: the header's content (logo, club name, Nights, Organise, Admin, Me) sits in the page
/// column, not at the window edges, and every page ends with a footer holding the "Powered by BGG" logo
/// linked to BGG and a link to the GameKnights repository. Set ORG_SHOTS to a folder to keep screenshots.
/// </summary>
[Collection(AppCollection.Name)]
public class LayoutFrameTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(1920, 1080)]
    [InlineData(375, 812)]
    public async Task The_header_lines_up_with_the_page_column_and_the_footer_credits_BGG_and_GameKnights(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("#me-menu")).ToBeAttachedAsync();

        await page.GotoAsync(app.BaseUrl + "/");
        await HeaderInColumnAsync(page, width);
        await FooterAsync(page);
        await NoSidewaysScrollAsync(page);
        await Shot(page, $"layout-home-{width}.png");

        await page.GotoAsync(app.BaseUrl + "/me");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToBeVisibleAsync();
        await HeaderInColumnAsync(page, width);
        await FooterAsync(page);
        await NoSidewaysScrollAsync(page);
        await Shot(page, $"layout-me-{width}.png");
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_signed_out_visitor_and_the_not_found_page_have_the_Discussions_link(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        foreach (var path in new[] { "/", "/no-such-page-75" })
        {
            await page.GotoAsync(app.BaseUrl + path);
            var talk = page.GetByRole(AriaRole.Contentinfo).GetByRole(AriaRole.Link, new() { Name = "Feedback and issues on GitHub (opens in a new tab)" });
            await Assertions.Expect(talk).ToHaveAttributeAsync("href", "https://github.com/MrHinsh/GameKnights/discussions");
            await NoSidewaysScrollAsync(page);
        }
        await Shot(page, $"layout-footer-signed-out-{width}.png");
    }

    [Theory]
    [InlineData(641)]
    [InlineData(768)]
    [InlineData(1024)]
    public async Task Every_header_item_stays_on_one_line_and_every_control_is_at_least_24px(int width)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 900 } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("#me-menu")).ToBeAttachedAsync();
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.Locator(".topbar .me-toggle")).ToBeVisibleAsync();

        // UX-0012: one line each (a wrapped item has more than one line box); UX-0010: 24 by 24 at least.
        var problems = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('.topbar-in a, .topbar-in button')]
            .filter(el => el.offsetParent)
            .flatMap(el => {
                const r = el.getBoundingClientRect(), out = [];
                const walker = document.createTreeWalker(el, NodeFilter.SHOW_TEXT), tops = new Set();
                for (let n; (n = walker.nextNode());) {
                    if (!n.textContent.trim() || !n.parentElement.offsetParent || n.parentElement.closest('[aria-hidden=true]')) continue;
                    const range = document.createRange(); range.selectNodeContents(n);
                    [...range.getClientRects()].filter(x => x.width > 0).forEach(x => tops.add(Math.round(x.top)));
                }
                if (tops.size > 1) out.push(el.textContent.trim() + ' wraps');
                if (r.width < 24 || r.height < 24) out.push(el.textContent.trim() + ` is ${r.width}x${r.height}`);
                return out;
            })");
        Assert.True(problems.Length == 0, string.Join("; ", problems));
        var tops = await page.EvaluateAsync<double[]>("() => [...document.querySelectorAll('.topbar-in > *')].filter(e => e.offsetParent).map(e => e.getBoundingClientRect().top + e.getBoundingClientRect().height / 2)");
        Assert.True(tops.Max() - tops.Min() < 12, "The header items sit on more than one row.");
        await NoSidewaysScrollAsync(page);
        await Shot(page, $"layout-header-{width}.png");
    }

    private static async Task HeaderInColumnAsync(IPage page, int width)
    {
        // Edges of main's content box and of the header's content: the brand's left and the Me button's right.
        var e = await page.EvaluateAsync<double[]>(@"() => {
            const m = document.querySelector('main'), s = getComputedStyle(m), r = m.getBoundingClientRect();
            const b = document.querySelector('.topbar .brand').getBoundingClientRect();
            const me = document.querySelector('.topbar .me-toggle');
            const mr = me && me.offsetParent ? me.getBoundingClientRect().right : -1;
            return [r.left + parseFloat(s.paddingLeft), r.right - parseFloat(s.paddingRight), b.left, mr];
        }");
        Assert.True(Math.Abs(e[2] - e[0]) <= 1, $"The header starts at {e[2]}px, the page column at {e[0]}px.");
        if (width > 640)
        {
            Assert.InRange(e[3], e[1] - 1, e[1] + 1);
            // In bounds: at a wide window the header content is well inside the window edges.
            if (width >= 1280) Assert.True(e[2] > 100, $"The header starts at {e[2]}px, at the window edge.");
        }
    }

    private static async Task FooterAsync(IPage page)
    {
        var footer = page.GetByRole(AriaRole.Contentinfo);
        var bgg = footer.GetByRole(AriaRole.Link, new() { Name = "Powered by BGG" });
        await Assertions.Expect(bgg).ToHaveAttributeAsync("href", "https://boardgamegeek.com");
        await Assertions.Expect(bgg.GetByRole(AriaRole.Img, new() { Name = "Powered by BGG" })).ToBeVisibleAsync();
        Assert.True(await bgg.Locator("img").EvaluateAsync<bool>("i => i.complete && i.naturalWidth > 0"), "The BGG logo did not load.");
        var repo = footer.GetByRole(AriaRole.Link, new() { Name = "GameKnights" });
        await Assertions.Expect(repo).ToHaveAttributeAsync("href", "https://github.com/MrHinsh/GameKnights");
        // #75: feedback, issues and bugs go to the project's Discussions, in a new tab, as its own 44px target.
        var talk = footer.GetByRole(AriaRole.Link, new() { Name = "Feedback and issues on GitHub (opens in a new tab)" });
        await Assertions.Expect(talk).ToHaveAttributeAsync("href", "https://github.com/MrHinsh/GameKnights/discussions");
        await Assertions.Expect(talk).ToHaveAttributeAsync("target", "_blank");
        await Assertions.Expect(talk).ToHaveAttributeAsync("rel", "noopener noreferrer");
        Assert.True((await talk.BoundingBoxAsync())!.Height >= 44, "The Discussions link is under 44px tall.");
        await Assertions.Expect(footer.GetByText("Posts there are public")).ToBeVisibleAsync();

        // The footer's links end above the phone's fixed tab bar when scrolled to the bottom.
        await page.EvaluateAsync("() => window.scrollTo(0, document.body.scrollHeight)");
        var clear = await page.EvaluateAsync<bool>(@"() => {
            const t = document.querySelector('.tabbar');
            if (!t || getComputedStyle(t).display === 'none') return true;
            const top = t.getBoundingClientRect().top;
            return [...document.querySelectorAll('.site-foot a')].every(a => a.getBoundingClientRect().bottom <= top);
        }");
        Assert.True(clear, "The footer sits under the tab bar.");
    }

    private static async Task NoSidewaysScrollAsync(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"), "The page scrolls sideways.");

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }
}
