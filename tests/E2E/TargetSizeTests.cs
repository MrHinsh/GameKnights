using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// UX-0010 (WCAG 2.2 SC 2.5.8, FR-033): at 390px wide every control on the night page, Build tables and Club
/// settings is at least 24×24px, and the page's primary actions are 44px tall. The header is left out (its own work).
/// </summary>
[Collection(AppCollection.Name)]
public class TargetSizeTests(RunningApp app)
{
    private const string Measure = """
        () => [...document.querySelectorAll('main a[href], main button, main input:not([type=hidden]), main select, main textarea, main summary, main [role=button]')]
          .filter(e => !(e.tagName === 'A' && !e.classList.contains('button') && !e.matches('[href*="boardgamegeek.com"], .inline-target') && e.closest('p, li, td, th, .note, .help')))
          .filter(e => { const r = e.getBoundingClientRect(); const s = getComputedStyle(e); return r.width > 0 && r.height > 0 && s.visibility !== 'hidden'; })
          .map(e => { const r = e.getBoundingClientRect(); return { w: r.width, h: r.height, primary: e.classList.contains('primary'), what: (e.tagName + ' ' + (e.getAttribute('aria-label') || e.textContent || e.id || '')).trim().slice(0, 50) }; })
        """;

    /// <summary>
    /// Each page at a phone (390 and 375) and a desktop (1280). The retest of 0.0.357 added the BGG links on the night page
    /// and Collection, the checkboxes on Policies and Admin › Email, and the Policies link on Club settings.
    /// </summary>
    public static TheoryData<string, int, int> Pages
    {
        get
        {
            var data = new TheoryData<string, int, int>();
            foreach (var path in new[] { "night", "/organiser/build-tables", "/organiser/club", "/collection", "/organiser/placement-rules", "/admin/email" })
            {
                foreach (var (w, h) in new[] { (390, 844), (375, 812), (1280, 900) })
                {
                    data.Add(path, w, h);
                }
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Every_control_is_at_least_24px_and_primary_actions_44px(string path, int width, int height)
    {
        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/sign-in");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        if (path == "night")
        {
            await page.GotoAsync(app.BaseUrl + "/");
            await page.GetByRole(AriaRole.Link, new() { Name = "See who's coming and pick games" }).ClickAsync();
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);
        }
        else
        {
            await page.GotoAsync(app.BaseUrl + path);
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        }

        await page.WaitForTimeoutAsync(500);
        var controls = await page.EvaluateAsync<Control[]>(Measure);
        Assert.NotEmpty(controls);
        var small = controls.Where(c => c.W < 23.5 || c.H < 23.5).Select(c => $"{c.What} {c.W:0}x{c.H:0}").ToList();
        var lowPrimary = controls.Where(c => phone && c.Primary && c.H < 43.5).Select(c => $"{c.What} {c.W:0}x{c.H:0}").ToList();
        Assert.True(small.Count == 0, "Under 24px: " + string.Join("; ", small));
        Assert.True(lowPrimary.Count == 0, "Primary under 44px: " + string.Join("; ", lowPrimary));
    }

    public sealed class Control
    {
        public double W { get; set; }

        public double H { get; set; }

        public bool Primary { get; set; }

        public string What { get; set; } = "";
    }
}
