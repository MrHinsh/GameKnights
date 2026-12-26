using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The Night page as docs/design-canvas/game-nights/core/NightPage.html draws it: a phone opens on Who's coming;
/// each game says how many picked it 1st, 2nd and 3rd, and "who (n)" lists them (a sheet on a phone, a pop-over on
/// desktop); "You're coming ✓" with Change, which opens the withdraw sheet; "Pick your games →" opens My picks; the
/// filters (the Filters sheet on a phone, a chip's dialog on desktop). Picking happens on My picks, where an OK
/// given before shows "OK from last time" (FR-101-12). At 390, 320 and 1280 px; nothing past the right edge.
/// </summary>
[Collection(AppCollection.Name)]
public class NightPageRanksTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 320, 568 }, { 1280, 900 } };

    private async Task<IPage> PageAsync(int width, int height)
    {
        var context = await app.Browser.NewContextAsync(width < 768
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, IsMobile = true, HasTouch = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height } });
        return await context.NewPageAsync();
    }

    private async Task<IPage> JoinedAsync(int width, int height, string name)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAndPickAsync(page, name);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/picks/"));
        return page;
    }

    private static Task Live(IPage page) => Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

    private static async Task GamesAsync(IPage page, int width)
    {
        if (width < 768)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered \\(") }).ClickAsync();
        }
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_phone_opens_on_who_is_coming_and_each_game_says_who_picked_it(int width, int height)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        if (width < 768)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") })).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(page.Locator(".np-games")).ToBeHiddenAsync();
        }
        else
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Who's coming" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Games offered" })).ToBeVisibleAsync();
        }

        await MyPagesTests.NoSideScrollAsync(page);
        await GamesAsync(page, width);
        var picked = page.Locator("li.np-game").Filter(new() { Has = page.Locator(".np-act") }).First;
        await Assertions.Expect(picked.Locator(".np-c1")).ToHaveTextAsync(new Regex(@"^1st by \d+$"));
        await Assertions.Expect(picked.Locator(".np-c2")).ToHaveTextAsync(new Regex(@"^2nd by \d+$"));
        await Assertions.Expect(picked.Locator(".np-c3")).ToHaveTextAsync(new Regex(@"^3rd by \d+$"));
        await picked.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who picked ") }).ClickAsync();
        var who = page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex(@"^Who picked .+ \(\d+\)$") });
        await Assertions.Expect(who).ToBeVisibleAsync();
        await Assertions.Expect(who.Locator("li").First).ToContainTextAsync(new Regex("(1st|2nd|3rd)"));
        await who.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(who).ToHaveCountAsync(0);
        await MyPagesTests.NoSideScrollAsync(page);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Coming_shows_you_are_coming_with_cant_come_and_pick_your_games(int width, int height)
    {
        var page = await JoinedAsync(width, height, $"Comer{width}");
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        var hero = page.Locator(".np-hero");
        await Assertions.Expect(hero.GetByText("You're coming ✓")).ToBeVisibleAsync();
        await Assertions.Expect(hero.GetByRole(AriaRole.Link, new() { Name = "Pick your games →" })).ToHaveAttributeAsync("href", new Regex("/picks/"));
        await Assertions.Expect(page.Locator(width < 768 ? ".np-person.np-me" : "tr.np-me").GetByRole(AriaRole.Link, new() { Name = "Edit my picks" })).ToBeVisibleAsync();
        await MyPagesTests.NoSideScrollAsync(page);

        await hero.GetByRole(AriaRole.Button, new() { Name = "Can't come?" }).ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Can't come?" });
        await Assertions.Expect(sheet).ToContainTextAsync("You're coming to ");
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await Assertions.Expect(hero.GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).Or(hero.GetByRole(AriaRole.Link, new() { Name = "I'm coming" }))).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_filters_narrow_the_games_and_say_how_many_match(int width, int height)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await GamesAsync(page, width);

        if (width < 768)
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Filters", Exact = true }).ClickAsync();
            var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
            await Assertions.Expect(sheet.GetByRole(AriaRole.Group).Or(sheet.Locator("legend"))).Not.ToHaveCountAsync(0);
            await sheet.GetByRole(AriaRole.Button, new() { Name = "Light (1–2)", Exact = true }).ClickAsync();
            await sheet.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^Show \d+ games?$") }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Filters · 1" })).ToBeVisibleAsync();
        }
        else
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Complexity ▾" }).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Complexity" });
            await dialog.GetByLabel("Light (1–2)").CheckAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        }

        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Light" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".np-games").GetByText(new Regex(@"^\d+ of \d+ games$")).First).ToBeAttachedAsync();
        await MyPagesTests.NoSideScrollAsync(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove Light" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Light" })).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task On_my_picks_an_ok_from_last_time_is_offered_and_never_looks_saved(int width, int height)
    {
        // An OK given before is offered as "OK from last time"; the button shows only what tonight's ballot holds (#113).
        var page = await JoinedAsync(width, height, $"Rememberer{width}");
        var ok = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^OK: ") }).Nth(3);
        var name = (await ok.GetAttributeAsync("aria-label"))!["OK: ".Length..];
        await ok.ClickAsync();
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/nights/[^/]+(\\?|$)"));
        await page.GoBackAsync();
        await page.ReloadAsync();
        await Live(page);
        var again = page.GetByRole(AriaRole.Button, new() { Name = $"OK: {name}" });
        await Assertions.Expect(again).ToHaveAttributeAsync("aria-pressed", "true");
        await again.ClickAsync();
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/nights/[^/]+(\\?|$)"));
        await page.GoBackAsync();
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(page.Locator(".np-game").Filter(new() { HasText = name }).Locator(".mp-last")).ToContainTextAsync("OK from last time");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"OK: {name}" })).ToHaveAttributeAsync("aria-pressed", "false");

        // Any other change (here, picking another game) leaves the carried mark out of tonight's ballot: after a reload
        // it still says "from last time" (a mark written tonight would not).
        var other = page.Locator(".np-game").Filter(new() { HasNotText = name }).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^(Pick|1st): ") }).First;
        await other.ClickAsync();
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/nights/[^/]+(\\?|$)"));
        await page.GoBackAsync();
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(page.Locator(".np-game").Filter(new() { HasText = name }).Locator(".mp-last")).ToContainTextAsync("OK from last time");

        // One tap takes the offer: it is on tonight's ballot, and stays so.
        await page.GetByRole(AriaRole.Button, new() { Name = $"OK: {name}" }).ClickAsync();
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/nights/[^/]+(\\?|$)"));
        await page.GoBackAsync();
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"OK: {name}" })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(page.Locator(".np-game").Filter(new() { HasText = name }).Locator(".mp-last")).ToHaveCountAsync(0);
    }

    /// <summary>
    /// A "Not for me" that is not on tonight's ballot is not shown: Build tables would offer the person that game (#113). The game
    /// is listed like any other.
    /// </summary>
    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task On_my_picks_a_not_for_me_that_is_not_saved_does_not_show(int width, int height)
    {
        var page = await JoinedAsync(width, height, $"Forgetter{width}");
        var no = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not for me: ") }).Nth(3);
        var name = (await no.GetAttributeAsync("aria-label"))!["Not for me: ".Length..];
        await no.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Show Not for me (1)" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Show Not for me (1)" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = $"Not for me: {name}" }).ClickAsync();
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/nights/[^/]+(\\?|$)"));
        await page.GoBackAsync();
        await page.ReloadAsync();
        await Live(page);

        var card = page.Locator(".np-game").Filter(new() { HasText = name });
        await Assertions.Expect(card).ToBeVisibleAsync();
        await Assertions.Expect(card.GetByRole(AriaRole.Button, new() { Name = $"Not for me: {name}" })).ToHaveAttributeAsync("aria-pressed", "false");
        await Assertions.Expect(card.Locator(".mp-last")).ToHaveCountAsync(0);
    }
}
