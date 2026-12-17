using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Board 1d on a Democracy night (FR-101-11): "Your ranking" with one empty place per rank the night allows, then
/// "Games on offer" with Pick, OK and Not for me on every card; Pick fills the next place and reads "Picked · 2nd ✓";
/// ↑ ↓ ✕ in the ranking; a full ranking disables Pick and says why; Not for me hidden by default behind a remembered
/// link; a ranked name jumps to its card; cards never move. At 390, 320 and 1280 px. Screenshots go to NIGHT_SHOTS.
/// </summary>
[Collection(AppCollection.Name)]
public class NightPageRanksTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 390, 844 }, { 320, 568 }, { 1280, 900 } };

    private async Task<IPage> JoinedAsync(int width, int height, string name)
    {
        var context = await app.Browser.NewContextAsync(width < 768
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, IsMobile = true, HasTouch = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height } });
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAsync(page, name);
        await page.WaitForURLAsync(new Regex("/picks/"));
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        return page;
    }

    private static Task Live(IPage page) => Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

    private static ILocator Ranking(IPage page) => page.Locator(".gn-rank");

    private static ILocator Card(IPage page, string game) => page.Locator("li.gn-game").Filter(new() { Has = page.Locator(".gn-row-name", new() { HasTextRegex = new Regex("^" + Regex.Escape(game) + "$") }) });

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Pick_fills_the_next_place_tapping_again_unpicks_and_cards_never_move(int width, int height)
    {
        var page = await JoinedAsync(width, height, $"Ranker{width}");
        var ranking = Ranking(page);
        await Assertions.Expect(ranking.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex(@"^Your ranking\s*[·(]?\s*0 of 3\)?$") })).ToBeVisibleAsync();
        await Assertions.Expect(ranking.Locator(".gn-place.empty")).ToHaveCountAsync(3);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex(@"^Games on offer\s*[·(]?\s*\d+ of \d+\)?$") })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Complementary, new() { Name = "Your picks" })).ToHaveCountAsync(0);
        await Shot(page, $"ranks-empty-{width}.png");

        var names = page.Locator("li.gn-game .gn-row-name");
        var before = await names.AllTextContentsAsync();
        var (a, b) = (before[1], before[0]);
        await Card(page, a).GetByRole(AriaRole.Button, new() { Name = $"Pick {a}", Exact = true }).ClickAsync();
        await Assertions.Expect(Card(page, a).Locator(".pk.picked")).ToHaveTextAsync("Picked · 1st ✓");
        await Card(page, b).GetByRole(AriaRole.Button, new() { Name = $"Pick {b}", Exact = true }).ClickAsync();
        await Assertions.Expect(Card(page, b).Locator(".pk.picked")).ToHaveTextAsync("Picked · 2nd ✓");
        await Assertions.Expect(ranking.Locator(".gn-place-name")).ToHaveTextAsync([a, b]);
        await Assertions.Expect(ranking.Locator(".gn-place.empty")).ToHaveCountAsync(1);
        Assert.Equal(before, await names.AllTextContentsAsync());
        await Shot(page, $"ranks-two-{width}.png");

        // Tapping Picked again unpicks it; the next moves up.
        await Card(page, a).Locator(".pk.picked").ClickAsync();
        await Assertions.Expect(Card(page, b).Locator(".pk.picked")).ToHaveTextAsync("Picked · 1st ✓");
        await Assertions.Expect(Card(page, a).GetByRole(AriaRole.Button, new() { Name = $"Pick {a}", Exact = true })).ToBeVisibleAsync();
        Assert.Equal(before, await names.AllTextContentsAsync());

        if (width >= 768)
        {
            // Desktop: Games on offer on the left; Your ranking on the right, above Who's coming.
            var placed = await page.EvaluateAsync<bool>("""
                () => { const g = document.querySelector('.gn-games').getBoundingClientRect(), r = document.querySelector('.gn-rank').getBoundingClientRect(), w = document.querySelector('.gn-who').getBoundingClientRect();
                        return g.right <= r.left + 1 && r.bottom <= w.top + 1 && Math.abs(r.left - w.left) < 2; }
                """);
            Assert.True(placed, "Your ranking is not in the right column above Who's coming.");
        }
        else
        {
            // Phone: the ranking tops the Games tab and is not on the Who's coming tab.
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }).ClickAsync();
            await Assertions.Expect(ranking).ToBeHiddenAsync();
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games \\(") }).ClickAsync();
        }

        await MyPagesTests.NoSideScrollAsync(page);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task Order_free_a_place_mark_ok_and_a_full_ranking_disables_pick_and_says_why(int width, int height)
    {
        var page = await JoinedAsync(width, height, $"Orderer{width}");
        var ranking = Ranking(page);
        var games = await page.Locator("li.gn-game .gn-row-name").AllTextContentsAsync();
        var (a, b, c, d) = (games[0], games[1], games[2], games[3]);
        foreach (var g in new[] { a, b, c })
        {
            await Card(page, g).GetByRole(AriaRole.Button, new() { Name = $"Pick {g}", Exact = true }).ClickAsync();
            await Assertions.Expect(Card(page, g).Locator(".pk.picked")).ToBeVisibleAsync();
        }

        // Full: Pick is disabled on the others, with the board's line.
        await Assertions.Expect(ranking.GetByRole(AriaRole.Heading)).ToContainTextAsync("3 of 3, full");
        await Assertions.Expect(Card(page, d).GetByRole(AriaRole.Button, new() { Name = $"Pick {d}", Exact = true })).ToBeDisabledAsync();
        await Assertions.Expect(page.Locator("#gn-full")).ToHaveTextAsync("Your 3 places are full: ✕ one in your ranking to pick another.");
        await Shot(page, $"ranks-full-{width}.png");

        // ↓ on 1st swaps it with 2nd; ✕ frees a place.
        await ranking.GetByRole(AriaRole.Button, new() { Name = $"Move {a} down" }).ClickAsync();
        await Assertions.Expect(ranking.Locator(".gn-place-name")).ToHaveTextAsync([b, a, c]);
        await ranking.GetByRole(AriaRole.Button, new() { Name = $"Move {c} up" }).ClickAsync();
        await Assertions.Expect(ranking.Locator(".gn-place-name")).ToHaveTextAsync([b, c, a]);
        await ranking.GetByRole(AriaRole.Button, new() { Name = $"Take {c} out of your ranking" }).ClickAsync();
        await Assertions.Expect(ranking.Locator(".gn-place-name")).ToHaveTextAsync([b, a]);
        await Assertions.Expect(Card(page, d).GetByRole(AriaRole.Button, new() { Name = $"Pick {d}", Exact = true })).ToBeEnabledAsync();

        // OK on a picked game unpicks it and marks it.
        await Card(page, a).GetByRole(AriaRole.Button, new() { Name = $"OK: {a}" }).ClickAsync();
        await Assertions.Expect(Card(page, a).GetByRole(AriaRole.Button, new() { Name = $"OK: {a}" })).ToHaveTextAsync("OK ✓");
        await Assertions.Expect(ranking.Locator(".gn-place-name")).ToHaveTextAsync([b]);

        // A ranked name jumps to its card, briefly highlighted.
        await ranking.GetByRole(AriaRole.Link, new() { Name = b }).ClickAsync();
        await Assertions.Expect(Card(page, b)).ToHaveClassAsync(new Regex("gn-flash"));
        await Assertions.Expect(Card(page, b)).ToBeInViewportAsync();
        await MyPagesTests.NoSideScrollAsync(page);
    }

    [Fact]
    public async Task Not_for_me_is_hidden_by_default_behind_a_link_and_the_choice_is_remembered()
    {
        var page = await JoinedAsync(390, 844, "Nopicker");
        var games = await page.Locator("li.gn-game .gn-row-name").AllTextContentsAsync();
        var total = games.Count;
        var x = games[2];

        // Marked this visit, the card stays where it is (cards never move).
        await Card(page, x).GetByRole(AriaRole.Button, new() { Name = $"Not for me: {x}" }).ClickAsync();
        await Assertions.Expect(Card(page, x).GetByRole(AriaRole.Button, new() { Name = $"Not for me: {x}" })).ToHaveTextAsync("Not for me ✓");
        Assert.Equal(games, await page.Locator("li.gn-game .gn-row-name").AllTextContentsAsync());

        // Next visit it is hidden, with "Show Not for me (1)" on the heading line.
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(Card(page, x)).ToHaveCountAsync(0);
        var link = page.GetByRole(AriaRole.Button, new() { Name = "Show Not for me (1)" });
        await Assertions.Expect(link).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".gn-offer-head h2")).ToContainTextAsync($"{total - 1} of {total}");
        await Shot(page, "ranks-notforme-390.png");
        await link.ClickAsync();
        await Assertions.Expect(Card(page, x)).ToHaveCountAsync(1);

        // Remembered in this browser.
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(Card(page, x)).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Hide Not for me (1)" }).ClickAsync();
        await Assertions.Expect(Card(page, x)).ToHaveCountAsync(0);
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(1280, 900)]
    public async Task A_remembered_ok_shows_from_last_time_and_is_saved_only_when_tapped(int width, int height)
    {
        // FR-101-12, board 1d frame D: an OK given before shows as set with "OK from last time"; the ballot is unchanged until saved.
        var page = await JoinedAsync(width, height, $"Rememberer{width}");
        var x = (await page.Locator("li.gn-game .gn-row-name").AllTextContentsAsync())[3];
        var ok = Card(page, x).GetByRole(AriaRole.Button, new() { Name = $"OK: {x}" });
        await ok.ClickAsync();
        await Assertions.Expect(ok).ToHaveTextAsync("OK ✓");
        await ok.ClickAsync();
        await Assertions.Expect(ok).ToHaveTextAsync("OK");

        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(Card(page, x).Locator(".gn-meta")).ToContainTextAsync("OK from last time");
        await Assertions.Expect(ok).ToHaveTextAsync("OK ✓");
        await Shot(page, $"ranks-remembered-{width}.png");

        // Tapping it saves it for tonight: the note goes, the mark stays.
        await ok.ClickAsync();
        await Assertions.Expect(Card(page, x).Locator(".gn-meta")).Not.ToContainTextAsync("from last time");
        await Assertions.Expect(ok).ToHaveTextAsync("OK ✓");
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(ok).ToHaveTextAsync("OK ✓");
        await Assertions.Expect(Card(page, x).Locator(".gn-meta")).Not.ToContainTextAsync("from last time");
    }

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("NIGHT_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }
}
