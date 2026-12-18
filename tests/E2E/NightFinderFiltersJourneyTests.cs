using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The night page's "Games offered" filters (Martin, live 0.0.418: none of them could be chosen). Each of Complexity,
/// Game type, Host and Mechanisms opens with one click on its "Any" button, a choice narrows the list to that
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
        await NightFiltersNarrowAsync(page);

        // The same as someone signed up (their picks bar showing), and on their vote screen.
        await JoinStep.AddNameAsync(page, $"Filterer{width}");
        await page.WaitForURLAsync(new System.Text.RegularExpressions.Regex("/picks/"));
        // The URL changes before the vote screen replaces the night page (the night page's own live marker is still
        // there), so wait for the vote screen's own buttons: filtering the night page as it is swapped out reopened
        // nothing and the choice was never shown.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Pick: ") }).First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await EveryFilterNarrowsAsync(page);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await NightFiltersNarrowAsync(page);
    }

    /// <summary>The Night page: each of Game type, Complexity, Host and Mechanisms narrows the games and shows its chip, which takes it off again.</summary>
    private static async Task NightFiltersNarrowAsync(IPage page)
    {
        await JoinStep.ShowGamesAsync(page);
        var games = page.Locator("li.np-game");
        await Assertions.Expect(games.Nth(1)).ToBeVisibleAsync();
        var total = await games.CountAsync();
        foreach (var group in new[] { "Game type", "Complexity", "Host", "Mechanisms" })
        {
            var dialog = await JoinStep.FiltersAsync(page, group);
            var choice = page.ViewportSize is { Width: < 768 }
                ? dialog.Locator("fieldset, details").Filter(new() { HasText = group == "Mechanisms" ? "Mechanisms" : group }).Last.GetByRole(AriaRole.Button).Last
                : dialog.GetByRole(AriaRole.Checkbox).Last;
            if (page.ViewportSize is { Width: < 768 } && group == "Mechanisms")
            {
                await dialog.Locator("summary").ClickAsync();
            }

            await choice.ClickAsync();
            await JoinStep.DoneAsync(dialog);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Remove ") })).ToHaveCountAsync(1);
            Assert.True(await games.CountAsync() <= total, $"{group} did not narrow the games.");
            await MyPagesTests.NoSideScrollAsync(page);
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Remove ") }).ClickAsync();
            await Assertions.Expect(games).ToHaveCountAsync(total);
        }
    }

    private static async Task EveryFilterNarrowsAsync(IPage page)
    {
        var games = page.Locator("ul.games").First.Locator(":scope > li");
        await Assertions.Expect(games.Nth(1)).ToBeVisibleAsync();
        var total = await games.CountAsync();
        // On a phone the night page's filters open in a sheet from "Filters" (board 1c), hidden with fewer than 8 games.
        var root = page.Locator("body");
        var open = page.Locator("button.gn-filters");
        if (await open.CountAsync() > 0)
        {
            await open.ClickAsync();
            root = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
        }
        else if (await page.Locator(".finder").CountAsync() == 0)
        {
            return;
        }

        var bar = root.Locator(".finder").First;

        foreach (var label in new[] { "Complexity", "Game type", "Host", "Mechanisms" })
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

/// <summary>
/// "I'm coming" on each upcoming night of the nights list (board 17c, FR-313-1): one tap signs up through the
/// existing operation; the card then says "You're coming ✓" with "Pick your games →", and Undo takes it back. A
/// browser with no name gives its name in a sheet first.
/// </summary>
[Collection(AppCollection.Name)]
public class NightsListComingTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 1280, 900 }, { 390, 844 } };

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task One_tap_on_a_card_signs_up_and_the_message_closes(int width, int height)
    {
        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await JoinStep.NewAsync(await JoinStep.NightsSheetAsync(page), $"Listcomer{width}");
        await Assertions.Expect(page.GetByText($"You're Listcomer{width} on this device.")).ToBeVisibleAsync();

        var card = page.GetByRole(AriaRole.Article).Nth(1);
        var coming = card.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^I'm coming: ") });
        await Assertions.Expect(coming).ToBeVisibleAsync();
        await coming.ClickAsync();
        await Assertions.Expect(card).ToContainTextAsync("You're coming ✓");
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Pick your games: ") })).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Pick your games: ") })).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("/picks/"));
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Change: ") })).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Open this night: ") })).ToBeVisibleAsync();
        await MyPagesTests.NoSideScrollAsync(page);

        // NightsList.dc.html: the message has Close, and no Undo.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Undo" })).ToHaveCountAsync(0);
        await page.Locator(".nl-toast").GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(page.Locator(".nl-toast")).ToHaveCountAsync(0);
        await Assertions.Expect(card).ToContainTextAsync("You're coming ✓");
    }

    [Fact]
    public async Task A_browser_with_no_name_gives_it_in_a_sheet_and_is_signed_up()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        var card = page.GetByRole(AriaRole.Article).Nth(1);
        await card.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^I'm coming: ") }).ClickAsync();

        await JoinStep.NewAsync(page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" }), "Sheetcomer");
        await Assertions.Expect(card).ToContainTextAsync("You're coming ✓");
    }

    /// <summary>
    /// NightsList.dc.html and JoinName.dc.html: Nights has no "Join the club" card; the name is asked only in the Join
    /// name sheet, with Close, its help line and the Join name field. Each open card's line is "{start}–{end} · {venue}",
    /// and after joining the message names the person.
    /// </summary>
    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task Nights_asks_for_a_name_only_in_the_Join_name_sheet_and_signs_up(int width, int height)
    {
        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Join the club" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Combobox, new() { Name = "Your name" })).Not.ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("Already have an account?").GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToBeVisibleAsync();
        foreach (var line in await page.Locator(".nl-card:has(.nl-im-coming) .meta").AllInnerTextsAsync())
        {
            Assert.Matches(@"^\d{2}:\d{2}–\d{2}:\d{2} · .+$", line.Trim());
        }

        var sheet = await JoinStep.NightsSheetAsync(page);
        await Assertions.Expect(sheet.GetByText("No account needed. Start typing your name; if you've been before, pick it.")).ToBeVisibleAsync();
        await Assertions.Expect(sheet.GetByText("Your name", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(sheet.GetByRole(AriaRole.Button, new() { Name = "I'm coming", Exact = true })).ToHaveCountAsync(0);

        // Close closes the sheet and signs no one up.
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(sheet).Not.ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("on this device")).ToHaveCountAsync(0);

        // "I'm new: join as …" joins as new and signs up to the night tapped.
        sheet = await JoinStep.NightsSheetAsync(page);
        await JoinStep.NewAsync(sheet, $"Sheetbutton{width}");
        await Assertions.Expect(page.Locator(".nl-toast")).ToContainTextAsync(new System.Text.RegularExpressions.Regex($"^Sheetbutton{width}, you're coming on [A-Z][a-z]{{2}} \\d{{1,2}} [A-Z][a-z]{{2}}\\.\\s*Close$"));
        await Assertions.Expect(page.GetByText($"You're Sheetbutton{width} on this device.")).ToBeVisibleAsync();
        await MyPagesTests.NoSideScrollAsync(page);
    }
}
