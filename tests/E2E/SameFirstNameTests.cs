using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// UX-0007: where two people on the night page share a first name, each has their surname's initial ("Bella K.").
/// Two browsers add Bella Kirk and Bella Stone through the club link, then each takes their name off again.
/// </summary>
[Collection(AppCollection.Name)]
public class SameFirstNameTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Two_people_with_the_same_first_name_can_be_told_apart(int width, int height)
    {
        var surnames = new[] { $"Kirk{width}", $"Stone{width}" };
        var pages = new List<IPage>();
        foreach (var surname in surnames)
        {
            var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
            await OpenTheNightAsync(page);
            await page.GetByLabel("Not on the list? Type your name").FillAsync($"Bellatrix {surname}");
            await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
            await page.WaitForURLAsync(new Regex("/picks/"));
            pages.Add(page);
        }

        try
        {
            var viewer = pages[0];
            await OpenTheNightAsync(viewer);
            var rows = viewer.GetByRole(AriaRole.Rowheader).Filter(new() { HasTextRegex = new Regex("^Bellatrix") });
            await Assertions.Expect(rows).Not.ToHaveCountAsync(0);
            var shown = (await rows.AllInnerTextsAsync()).Select(t => t.Split('\n')[0].Trim()).ToList();
            // Each Bellatrix is told apart, never by a full surname (rules.md, First names; #42).
            Assert.Equal(shown.Count, shown.Distinct().Count());
            Assert.DoesNotContain(shown, n => n == "Bellatrix" || surnames.Any(s => n.Contains(s, StringComparison.Ordinal)));
            Assert.Contains(shown, n => n.StartsWith("Bellatrix K", StringComparison.Ordinal));
            Assert.Contains(shown, n => n.StartsWith("Bellatrix S", StringComparison.Ordinal));
        }
        finally
        {
            foreach (var page in pages)
            {
                await OpenTheNightAsync(page);
                // Wait for the "Coming along?" panel to show this browser's status before deciding: counting at once
                // could find no button while the panel was still rendering, leave the name on the night, and the
                // other size's run then sees two "Bellatrix K." rows.
                var leave = page.GetByRole(AriaRole.Button, new() { Name = "Can't make it" });
                // While Voting is open, signing up is "Pick your games" (T200); otherwise "I'm coming".
                var coming = page.GetByRole(AriaRole.Link, new() { Name = "Pick your games" }).Or(page.GetByRole(AriaRole.Button, new() { Name = "I'm coming" }));
                await Assertions.Expect(leave.Or(coming)).ToBeVisibleAsync();
                if (await leave.IsVisibleAsync())
                {
                    await leave.ClickAsync();
                    await Assertions.Expect(coming).ToBeVisibleAsync();
                }
            }
        }
    }

    private async Task OpenTheNightAsync(IPage page)
    {
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        if (!page.Url.Contains("/nights/", StringComparison.Ordinal))
        {
            await page.Locator("a[href*='/nights/']").First.ClickAsync();
            await Assertions.Expect(page.Locator("aside.gn-coming")).ToBeVisibleAsync();
        }
    }
}
