using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The night page's "Games offered" filters (Martin, live 0.0.418: none of them could be chosen). Each of Complexity,
/// Game type, Host and BGG mechanisms opens with one click on its "Any" button, a choice narrows the list to that
/// choice's count and shows its chip. Desktop 1280×900 and phone 375×812.
/// </summary>
[Collection(AppCollection.Name)]
public class NightFinderFiltersJourneyTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 1280, 900 }, { 375, 812 } };

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Each_filter_on_the_night_page_opens_and_a_choice_narrows_the_games_and_shows_a_chip(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(MyPagesTests.Size(width < 768))).NewPageAsync();
        Assert.Equal(height, page.ViewportSize!.Height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await EveryFilterNarrowsAsync(page);

        // The same as someone signed up (their picks bar showing), and on their vote screen.
        await page.GetByLabel("Not on the list? Type your name").FillAsync($"Filterer{width}");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/picks/"));
        // The URL changes before the vote screen replaces the night page (the night page's own live marker is still
        // there), so wait for the vote screen's own buttons: filtering the night page as it is swapped out reopened
        // nothing and the choice was never shown.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Pick: ") }).First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await EveryFilterNarrowsAsync(page);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await EveryFilterNarrowsAsync(page);
    }

    private static async Task EveryFilterNarrowsAsync(IPage page)
    {
        var games = page.Locator("ul.games").First.Locator(":scope > li");
        await Assertions.Expect(games.Nth(1)).ToBeVisibleAsync();
        var total = await games.CountAsync();
        var bar = page.Locator(".finder").First;

        foreach (var label in new[] { "Complexity", "Game type", "Host", "BGG mechanisms" })
        {
            var filter = GameTypeJourneyTests.Field(bar, label).Locator("details.filter");
            var summary = filter.Locator("summary");
            await Assertions.Expect(summary).ToHaveTextAsync("Any");

            // One click, as a person would: the choices show and can be clicked where they are.
            await summary.ClickAsync();
            var choices = filter.GetByRole(AriaRole.Button);
            await Assertions.Expect(choices.First).ToBeVisibleAsync();
            await MyPagesTests.Shot(page, $"night-filter-{label.Replace(' ', '-')}-{page.ViewportSize!.Width}-{new Uri(page.Url).Segments.Length}.png");

            // The choice that leaves the fewest games.
            var counts = (await choices.Locator(".meta").AllTextContentsAsync()).Select(int.Parse).ToList();
            var pick = counts.IndexOf(counts.Min());
            var choice = choices.Nth(pick);
            var name = (await choice.TextContentAsync())!.Trim();
            name = name[..name.LastIndexOf(' ')].Trim();
            await choice.ClickAsync(); // a real click: fails if anything covers the choice
            await Assertions.Expect(choice).ToHaveAttributeAsync("aria-pressed", "true");

            await Assertions.Expect(games).ToHaveCountAsync(counts[pick]);
            Assert.True(counts[pick] < total || counts.Count == 1, $"{label}: a choice should narrow the {total} games.");
            var remove = page.GetByRole(AriaRole.Button, new() { Name = $"Remove filter {name}" });
            await Assertions.Expect(remove).ToBeVisibleAsync();
            await Assertions.Expect(summary).ToContainTextAsync(name);
            await MyPagesTests.NoSideScrollAsync(page);

            await summary.ClickAsync();
            await Assertions.Expect(filter).Not.ToHaveAttributeAsync("open", "");
            await remove.ClickAsync();
            await Assertions.Expect(games).ToHaveCountAsync(total);
        }
    }
}
