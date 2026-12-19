using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Two people on the night page who share a first name each show by their own "Your name" (rules.md, Your name; #42).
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
            await JoinStep.AddNameAndPickAsync(page, $"Bellatrix {surname}");
            await page.WaitForURLAsync(new Regex("/picks/"));
            pages.Add(page);
        }

        try
        {
            var viewer = pages[0];
            await OpenTheNightAsync(viewer);
            await JoinStep.ShowPeopleAsync(viewer);
            // The table on a desktop, the list of people on a phone (board 1c).
            var rows = viewer.Locator(".np-who td > b:visible, .np-person b:visible").Filter(new() { HasTextRegex = new Regex("^(You · )?Bellatrix") }); // the viewer's own row reads "You · Bellatrix …"
            await Assertions.Expect(rows).Not.ToHaveCountAsync(0);
            var shown = (await rows.AllInnerTextsAsync()).Select(t => t.Split('\n')[0].Trim().Replace("You · ", "", StringComparison.Ordinal)).ToList();
            // Each Bellatrix shows by the name they typed, so they are told apart (rules.md, Your name; #42).
            Assert.All(surnames, s => Assert.Contains(shown, n => n.StartsWith($"Bellatrix {s}", StringComparison.Ordinal)));
        }
        finally
        {
            foreach (var page in pages)
            {
                await OpenTheNightAsync(page);
                // Wait for the hero to show this browser's status before deciding: counting at once could find no
                // button while it was still rendering, leave the name on the night, and the other size's run then
                // sees two Bellatrix rows. "Change" opens the withdraw sheet.
                var leave = page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Change" });
                // "I'm coming" is a link to the picks page while Voting is open (T200), otherwise a button.
                var coming = page.GetByRole(AriaRole.Link, new() { Name = "I'm coming" }).Or(page.GetByRole(AriaRole.Button, new() { Name = "I'm coming" }));
                await Assertions.Expect(leave.Or(coming)).ToBeVisibleAsync();
                if (await leave.IsVisibleAsync())
                {
                    await leave.ClickAsync();
                    await page.GetByRole(AriaRole.Button, new() { Name = "Can't come? Withdraw from this night" }).ClickAsync();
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
            await Assertions.Expect(page.Locator(".np-hero")).ToBeVisibleAsync();
        }
    }
}
