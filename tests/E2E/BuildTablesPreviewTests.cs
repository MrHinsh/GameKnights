using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables (T254, Martin's report 2026-12-14): picking Points (Borda) on a night with offers and ballots shows its
/// proposed tables; after the page is opened again with Borda on the board, the ticked method shows its draft as in use,
/// and a click on it builds the preview again; every disabled option or control says why, next to it.
/// </summary>
public class BuildTablesPreviewTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Fact]
    public async Task Picking_Borda_shows_its_tables_and_the_ticked_method_is_never_blank()
    {
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(1280, 900);
        var methods = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Table building method" });
        var borda = methods.GetByRole(AriaRole.Radio).Nth(1);

        await borda.CheckAsync();
        var preview = page.GetByRole(AriaRole.Region, new() { Name = "Preview of Points (Borda)" });
        await Assertions.Expect(preview).ToContainTextAsync(new Regex("seats\\)"));
        await Assertions.Expect(page.Locator("[data-pick-refused]")).ToHaveCountAsync(0);

        // Use it, then open the page again: Borda is ticked and its draft shows, marked in use.
        await preview.GetByRole(AriaRole.Button, new() { Name = "Use this seating" }).ClickAsync();
        var ask = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Replace the board" });
        if (await ask.CountAsync() > 0)
        {
            await ask.GetByRole(AriaRole.Button, new() { Name = "Replace" }).ClickAsync();
        }

        await Assertions.Expect(page.Locator("section.table").First).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Assertions.Expect(borda).ToBeCheckedAsync();
        await Assertions.Expect(preview).ToBeVisibleAsync();
        await Assertions.Expect(preview.Locator("[data-in-use]")).ToContainTextAsync("In use");

        // A click on the method already ticked still builds its preview.
        await borda.ClickAsync();
        await Assertions.Expect(preview).ToContainTextAsync(new Regex("seats\\)"));
    }

    [Fact]
    public async Task Every_disabled_option_says_why_next_to_it()
    {
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(1280, 900);
        await Assertions.Expect(page.GetByRole(AriaRole.Radiogroup, new() { Name = "Table building method" })).ToBeVisibleAsync();

        var disabled = page.Locator(".bt-head-actions button:disabled, .bt-methods input:disabled, .bt-panel .bt-actions button:disabled");
        var n = await disabled.CountAsync();
        for (var i = 0; i < n; i++)
        {
            var control = disabled.Nth(i);
            var why = await control.GetAttributeAsync("aria-describedby");
            Assert.False(string.IsNullOrEmpty(why), $"A disabled control has no reason: {await control.EvaluateAsync<string>("e => e.outerHTML")}");
            var reason = page.Locator($"#{why}");
            await Assertions.Expect(reason).ToBeVisibleAsync();
            await Assertions.Expect(reason).ToHaveTextAsync(new Regex("^(Not available|Nothing to)"));
        }
    }
}
