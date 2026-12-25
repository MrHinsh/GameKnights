using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>The sheets drawn over a page by keyboard: focus goes in as one opens, Escape closes it, and focus goes back to what opened it.</summary>
[Collection(AppCollection.Name)]
public class FilterSheetKeyboardTests(RunningApp app)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Escape_closes_the_filters_and_focus_goes_back(bool phone)
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(phone))).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);

        foreach (var path in new[] { app.NightPath + "?view=guided", "/collection" })
        {
            await page.GotoAsync(app.BaseUrl + path);
            if (path != "/collection")
            {
                await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
                await JoinStep.ShowGamesAsync(page);
            }

            var opener = page.Locator("main").GetByRole(AriaRole.Button, new() { NameRegex = new Regex(phone ? "^Filters" : "^Game type") }).First;
            await Assertions.Expect(opener).ToBeEnabledAsync();
            await opener.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            var sheet = page.Locator(".np-ov [role=dialog]");
            await Assertions.Expect(sheet).ToBeFocusedAsync();

            await page.Keyboard.PressAsync("Escape");

            await Assertions.Expect(sheet).ToHaveCountAsync(0);
            await Assertions.Expect(opener).ToBeFocusedAsync();
        }
    }
}
