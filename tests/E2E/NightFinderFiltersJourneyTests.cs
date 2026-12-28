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
        await JoinStep.AddNameAndPickAsync(page, $"Filterer{width}");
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
        foreach (var group in new[] { "Game type", "Players", "Playing time", "Complexity", "Host", "Mechanisms" })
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

    /// <summary>My picks: each of Game type, Complexity, Host and Mechanisms narrows the games, and Clear takes it off again (MyPicks.html).</summary>
    private static async Task EveryFilterNarrowsAsync(IPage page)
    {
        var games = page.Locator("li.np-game");
        await Assertions.Expect(games.Nth(1)).ToBeVisibleAsync();
        var total = await games.CountAsync();
        var phone = page.ViewportSize is { Width: < 768 };
        foreach (var group in new[] { "Game type", "Players", "Playing time", "Complexity", "Host", "Mechanisms", "Teaching" })
        {
            var dialog = await JoinStep.FiltersAsync(page, group);
            if (phone && group == "Mechanisms")
            {
                await dialog.Locator("summary").ClickAsync();
            }

            var choice = phone
                ? dialog.Locator("fieldset").Filter(new() { Has = page.Locator("legend", new() { HasText = group }) }).GetByRole(AriaRole.Button).Last
                : dialog.GetByRole(AriaRole.Checkbox).Last;
            await choice.ClickAsync(); // a real click: fails if anything covers the choice
            await JoinStep.DoneAsync(dialog);
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            Assert.True(await games.CountAsync() <= total, $"{group} did not narrow the games.");
            await MyPagesTests.NoSideScrollAsync(page);

            dialog = await JoinStep.FiltersAsync(page, group);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Clear" }).ClickAsync();
            await JoinStep.DoneAsync(dialog);
            await Assertions.Expect(games).ToHaveCountAsync(total);
        }

        // "Hide what I've picked" (MyPicks.html): its own chip on desktop, the Your picks group on a phone.
        if (phone)
        {
            var dialog = await JoinStep.FiltersAsync(page, "Your picks");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Hide what I've picked" }).ClickAsync();
            await JoinStep.DoneAsync(dialog);
        }
        else
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Hide what I've picked", Exact = true }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Hide what I've picked", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
            // The filter in use shows as a removable chip under the search (GK.activeChips).
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Hide what I've picked" })).ToHaveTextAsync("Hide what I've picked ✕");
        }

        Assert.True(await games.CountAsync() <= total, "Hide what I've picked did not narrow the games.");
        await MyPagesTests.NoSideScrollAsync(page);
    }
}
/// <summary>
/// "I'm coming" on each upcoming night of the nights list (board 17c, FR-313-1): one tap signs up through the
/// existing operation; the card then says "You're coming ✓", with "Pick your games →" while picking is open. A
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
        // "Pick your games" is offered only while picking is open (NightsList.dc.html).
        var pick = card.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Pick your games: ") });
        if ((await card.InnerTextAsync()).Contains("Voting open"))
        {
            await Assertions.Expect(pick).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("/picks/"));
        }
        else
        {
            await Assertions.Expect(pick).ToHaveCountAsync(0);
        }

        await Assertions.Expect(card.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Can't come\\?: ") })).ToBeVisibleAsync();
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
