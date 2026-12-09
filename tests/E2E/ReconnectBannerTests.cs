using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>Blazor's default reconnect box never appears; the club's own themed banner stands in for it.</summary>
[Collection(AppCollection.Name)]
public class ReconnectBannerTests(RunningApp app)
{
    [Fact]
    public async Task The_default_reconnect_box_never_appears_and_the_banner_uses_the_theme_roles()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/theme");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        // Only the club's banner: Blazor built none of its own pieces.
        var banner = page.Locator("#components-reconnect-modal");
        await Assertions.Expect(banner).ToHaveCountAsync(1);
        await Assertions.Expect(banner).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(@"\breconnect\b"));
        await Assertions.Expect(page.Locator(".components-reconnect-overlay, .components-reconnect-dialog, dialog#components-reconnect-modal")).ToHaveCountAsync(0);
        await Assertions.Expect(banner).ToBeHiddenAsync();

        // Trying: hidden for the first two seconds, then a slim bar at the top in the bar's colours.
        await page.EvalOnSelectorAsync("#components-reconnect-modal", "e => e.classList.add('components-reconnect-show')");
        Assert.Equal("hidden", await banner.EvaluateAsync<string>("e => getComputedStyle(e).visibility"));
        await Assertions.Expect(banner).ToBeVisibleAsync(new() { Timeout = 5000 });
        await Assertions.Expect(banner.Locator(".reconnect-trying")).ToBeVisibleAsync();
        await Assertions.Expect(banner.Locator(".reconnect-trying")).ToContainTextAsync("Reconnecting to");
        await Assertions.Expect(banner.Locator(".reconnect-failed")).ToBeHiddenAsync();
        var colours = await page.EvaluateAsync<string[]>(@"() => {
            const e = document.getElementById('components-reconnect-modal');
            const probe = document.createElement('div');
            probe.style.background = 'var(--bar)'; probe.style.color = 'var(--bar-ink)';
            document.body.appendChild(probe);
            const want = [getComputedStyle(probe).backgroundColor, getComputedStyle(probe).color];
            probe.remove();
            const s = getComputedStyle(e);
            return [s.backgroundColor, want[0], s.color, want[1], s.position, s.top];
        }");
        Assert.Equal(colours[1], colours[0]);
        Assert.Equal(colours[3], colours[2]);
        Assert.Equal("fixed", colours[4]);
        Assert.Equal("0px", colours[5]);

        // Failed, paused and rejected show at once, each with a way to reload.
        foreach (var (state, shown) in new[] { ("failed", ".reconnect-failed"), ("resume-failed", ".reconnect-failed"), ("paused", ".reconnect-failed"), ("rejected", ".reconnect-rejected") })
        {
            await page.EvalOnSelectorAsync("#components-reconnect-modal", $"e => {{ e.className = 'reconnect components-reconnect-{state}'; }}");
            await Assertions.Expect(banner).ToBeVisibleAsync();
            await Assertions.Expect(banner.Locator(shown)).ToBeVisibleAsync();
            await Assertions.Expect(banner.Locator(shown).GetByRole(AriaRole.Button, new() { Name = "Reload page" })).ToBeVisibleAsync();
            await Assertions.Expect(banner.Locator(".reconnect-trying")).ToBeHiddenAsync();
        }

        // Printing hides it.
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        await Assertions.Expect(banner).ToBeHiddenAsync();
    }
}
