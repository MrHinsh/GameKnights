using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables v3 (T280; T254 kept): every disabled control says why, on a desktop and on a phone with the Tools sheet
/// open; a method tonight's ballots don't allow, or a preview that is refused, is shown with its reason.
/// </summary>
public class BuildTablesPreviewTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Every_disabled_control_says_why(int width, int height)
    {
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(width, height);
        await Assertions.Expect(page.Locator("header.bw-top")).ToBeVisibleAsync();
        if (width < 700)
        {
            await BuildTablesPage.ToolsButton(page).ClickAsync();
        }

        var disabled = page.Locator(".bw button:disabled:visible, .bw input:disabled:visible");
        var n = await disabled.CountAsync();
        Assert.True(n > 0, "Nothing is disabled on an empty night: Undo, Redo and Clear all should be.");
        for (var i = 0; i < n; i++)
        {
            var control = disabled.Nth(i);
            var why = await control.GetAttributeAsync("aria-describedby");
            Assert.False(string.IsNullOrEmpty(why), $"A disabled control has no reason: {await control.EvaluateAsync<string>("e => e.outerHTML")}");
            await Assertions.Expect(page.Locator($"#{why}")).ToHaveTextAsync(new Regex("^(Not available|Nothing to)"));
        }
    }
}
