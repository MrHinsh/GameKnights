using System.Globalization;
using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The attendee night experience to the approved boards: the night's page (board 1, FR-055c), hosting in place with
/// a game not on BGG (board 7 inside board 1; T231, T232), the vote screen (boards 2 and 3) and the nights list
/// (board 17, FR-055d), each at 1280x900 and 375x812. Screenshots go to NIGHT_SHOTS when it is set.
/// </summary>
[Collection(AppCollection.Name)]
public class NightPageBoardTests(RunningApp app)
{
    public static TheoryData<int, int> Sizes => new() { { 1280, 900 }, { 375, 812 } };

    private async Task<IPage> PageAsync(int width, int height) =>
        await (await app.Browser.NewContextAsync(width < 768
            ? new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height }, IsMobile = true, HasTouch = true }
            : new BrowserNewContextOptions { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();

    private async Task<IReadOnlyList<GameNightDto>> UpcomingAsync()
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken);
    }

    private static string When(GameNightDto n) => n.Date.ToString("dddd d MMMM", CultureInfo.InvariantCulture);

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_night_page_shows_the_hero_phases_places_who_is_coming_and_the_club_link(int width, int height)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        // One pill per phase, each with its close time or "until an organiser closes it".
        var phases = page.GetByRole(AriaRole.List, new() { Name = "Phases" }).GetByRole(AriaRole.Listitem);
        await Assertions.Expect(phases).ToHaveCountAsync(2);
        await Assertions.Expect(phases.First).ToHaveTextAsync(new Regex(@"^\s*Host call (closed|open ·|opens)"));
        await Assertions.Expect(phases.First).Not.ToContainTextAsync("(");
        await Assertions.Expect(phases.Nth(1)).ToContainTextAsync(new Regex("^\\s*Voting open · (closes|until an organiser closes it)"));
        await Assertions.Expect(page.Locator(".gn-count .count")).ToContainTextAsync(new Regex(@"\d+ (/ \d+ places|coming)"));

        // Board 1c: "I'm coming" in the hero; the games, then Who's coming beside them on desktop or behind the switch on a phone.
        await Assertions.Expect(page.Locator(".gn-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Coming along?" })).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Games offered" })).ToBeVisibleAsync();
        if (width < 768)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }).ClickAsync();
        }

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Who's coming and their picks" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".gn-foot a[href*='/n/']").Last).ToHaveAttributeAsync("href", new Regex("/n/[^/#]+$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Copy the club link" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Game nights" })).ToHaveCountAsync(0);
        await Shot(page, $"night-{width}.png");
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_host_hosts_from_the_night_page_with_the_other_hosts_games_in_view_and_adds_a_game_not_on_BGG(int width, int height)
    {
        var night = (await UpcomingAsync())[1]; // the Host call is open on the second night
        var path = app.ClubLinkPath + "/nights/" + night.Id.Value;

        // A first host offers Carcassonne.
        var first = await PageAsync(width, height);
        await JoinAndHost(first, path, $"Hostfirst{width}");
        await first.GetByLabel("Game name or BoardGameGeek link").FillAsync("Carcassonne");
        await first.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await first.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" }).ClickAsync();
        await Assertions.Expect(first.GetByRole(AriaRole.List, new() { Name = "Your nominations" })).ToContainTextAsync("Carcassonne");

        // A second host, hosting on the same page, sees the first host's game and who hosts it.
        var page = await PageAsync(width, height);
        await JoinAndHost(page, path, $"Hostsecond{width}");
        var offered = page.Locator(".gn-games");
        await Assertions.Expect(offered.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Carcassonne" })).ToContainTextAsync($"Hostfirst{width}");

        // Expansions are never listed as games to host.
        // Typed and searched with Enter straight away, without leaving the field (retest of 0.0.357: Search stayed
        // disabled and Enter did nothing until the field lost focus).
        var find = page.GetByLabel("Game name or BoardGameGeek link");
        await find.PressSequentiallyAsync("Cascadia");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true })).ToBeEnabledAsync();
        await find.PressAsync("Enter");
        var hits = page.GetByRole(AriaRole.List, new() { Name = "Search results" });
        await Assertions.Expect(hits).ToContainTextAsync("Cascadia");
        await Assertions.Expect(hits).Not.ToContainTextAsync("Landmarks");

        // Not on BGG: the host adds it with its details; its card says "Not on BGG" with a placeholder.
        await page.GetByRole(AriaRole.Button, new() { Name = "Not on BGG? Add it yourself" }).ClickAsync();
        var form = page.GetByRole(AriaRole.Form, new() { Name = "A game not on BGG" });
        var name = $"Homebrew Quest {width}";
        await form.GetByLabel("Name").FillAsync(name);
        await form.GetByLabel("Fewest players").FillAsync("2");
        await form.GetByLabel("Most players").FillAsync("5");
        await form.GetByLabel("Playing time (minutes)").FillAsync("45");
        await Shot(page, $"host-form-{width}.png");
        await form.GetByRole(AriaRole.Button, new() { Name = "Add and nominate" }).ClickAsync();
        var mine = page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = name });
        await Assertions.Expect(mine).ToContainTextAsync("Not on BGG");
        await Assertions.Expect(mine).ToContainTextAsync("2–5 players");
        await Assertions.Expect(mine.Locator(".placeholder")).ToHaveTextAsync("H");
        await Assertions.Expect(offered.GetByRole(AriaRole.Listitem).Filter(new() { HasText = name })).ToContainTextAsync("Not on BGG");

        // Its host changes its details.
        await mine.GetByRole(AriaRole.Button, new() { Name = $"Change the details of {name}" }).ClickAsync();
        await page.GetByRole(AriaRole.Form, new() { Name = "Change the game's details" }).GetByLabel("Most players").FillAsync("6");
        await page.Keyboard.PressAsync("Tab");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save details" }).ClickAsync();
        await Assertions.Expect(mine).ToContainTextAsync("2–6 players");

        // Save players takes a number typed and saved straight away, without leaving the field first.
        await mine.GetByLabel($"Most players for {name}").FillAsync("5");
        await mine.GetByRole(AriaRole.Button, new() { Name = "Save players" }).ClickAsync();
        await Assertions.Expect(mine).ToContainTextAsync("2–5 players");

        // Saved in the club's games: the first host finds it by name and can nominate it too.
        await first.GetByLabel("Game name or BoardGameGeek link").FillAsync(name);
        await first.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await Assertions.Expect(first.GetByRole(AriaRole.Button, new() { Name = $"Nominate {name}" })).ToBeEnabledAsync();
        await Shot(page, $"hosting-{width}.png");
    }

    [Fact]
    public async Task A_tutorial_link_is_kept_on_the_game_and_prefilled_on_the_next_nomination()
    {
        var night = (await UpcomingAsync())[1];
        var path = app.ClubLinkPath + "/nights/" + night.Id.Value;
        var first = await PageAsync(1280, 900);
        await JoinAndHost(first, path, "Tutorfirst");
        await NominateAsync(first, "Splendor");
        var item = first.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Splendor" });
        var tutorial = item.GetByLabel("Tutorial link");
        await Assertions.Expect(tutorial).ToHaveValueAsync(""); // no stored link: empty
        await tutorial.FillAsync("https://example.test/splendor-1");
        await tutorial.PressAsync("Tab");
        await item.GetByRole(AriaRole.Button, new() { Name = "Save link" }).ClickAsync();
        await Assertions.Expect(first.GetByText("Tutorial link saved for Splendor.")).ToBeAttachedAsync();

        // The next host to offer it gets the link prefilled, and their change becomes the game's.
        var second = await PageAsync(1280, 900);
        await JoinAndHost(second, path, "Tutorsecond");
        await NominateAsync(second, "Splendor");
        var theirItem = second.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Splendor" });
        var theirs = theirItem.GetByLabel("Tutorial link");
        await Assertions.Expect(theirs).ToHaveValueAsync("https://example.test/splendor-1");
        await theirs.FillAsync("https://example.test/splendor-2");
        await theirs.PressAsync("Tab");
        await theirItem.GetByRole(AriaRole.Button, new() { Name = "Save link" }).ClickAsync();
        await Assertions.Expect(second.GetByText("Tutorial link saved for Splendor.")).ToBeAttachedAsync();

        var third = await PageAsync(1280, 900);
        await JoinAndHost(third, path, "Tutorthird");
        await NominateAsync(third, "Splendor");
        await Assertions.Expect(third.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Splendor" }).GetByLabel("Tutorial link"))
            .ToHaveValueAsync("https://example.test/splendor-2");
    }

    [Fact]
    public async Task A_hosts_tutorial_link_is_still_there_after_a_reload_and_shows_on_the_game_card()
    {
        var night = (await UpcomingAsync())[1];
        var path = app.ClubLinkPath + "/nights/" + night.Id.Value;
        var page = await PageAsync(1280, 900);
        await JoinAndHost(page, path, "Tutorreload");
        await NominateAsync(page, "Carcassonne");
        var item = page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Carcassonne" });
        // Straight from typing to Save, as a person does: the button must take the click before the field's change reaches the server.
        await item.GetByLabel("Tutorial link").FillAsync("https://example.test/carcassonne-howto");
        await item.GetByRole(AriaRole.Button, new() { Name = "Save link" }).ClickAsync(new() { Timeout = 3000 });
        await Assertions.Expect(page.GetByText("Tutorial link saved for Carcassonne.")).ToBeAttachedAsync();

        // After a reload the host's field still has it, and the game card on the night's page links to it.
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await Assertions.Expect(page.Locator(".gn-games").GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Carcassonne" })
            .GetByRole(AriaRole.Link, new() { Name = "Tutorial" })).ToHaveAttributeAsync("href", "https://example.test/carcassonne-howto");
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Carcassonne" })
            .GetByLabel("Tutorial link")).ToHaveValueAsync("https://example.test/carcassonne-howto");
    }

    private static async Task NominateAsync(IPage page, string game)
    {
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync(game);
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = $"Nominate {game}" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Your nominations" })).ToContainTextAsync(game);
    }

    [Fact]
    public async Task On_a_phone_the_picks_bar_is_fixed_to_the_bottom_and_whos_coming_fits_with_no_sideways_scroll()
    {
        var page = await PageAsync(375, 812);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAsync(page, "Phonebar");

        // The vote screen (R01): the picks are part of the page, never laid over the games.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Phonebar's picks", Exact = true })).ToBeVisibleAsync();
        Assert.NotEqual("fixed", await page.Locator(".picks-panel").First.EvaluateAsync<string>("e => getComputedStyle(e).position"));
        await Shot(page, "vote-bar-375.png");

        // The night's page (board 1): the same bar, and Who's coming reflowed to the width.
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await AssertFixedToBottom(page, page.GetByRole(AriaRole.Complementary, new() { Name = "Your picks" }));
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }).ClickAsync();
        // Board 1c: on a phone Who's coming is a list, one row a person, never a wide table.
        await Assertions.Expect(page.Locator(".gn-people")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".gn-who table")).ToBeHiddenAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"), "The page scrolls sideways.");
        Assert.True(await page.Locator(".gn-people").EvaluateAsync<bool>("t => t.scrollWidth <= t.parentElement.clientWidth + 1"), "Who's coming is wider than the screen.");
        await Shot(page, "night-bar-375.png");
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task On_desktop_the_games_and_whos_coming_sit_side_by_side_and_on_a_phone_a_switch_shows_one(int width, int height)
    {
        // Board 1c (FR-305-2): side by side on desktop; on a phone Games first, Who's coming one tap away.
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        var games = page.Locator(".gn-games");
        var who = page.Locator(".gn-who");
        await Assertions.Expect(page.Locator(".gn-coming")).ToBeVisibleAsync();
        await Shot(page, $"whoscoming-{width}.png");
        if (width >= 768)
        {
            await Assertions.Expect(page.Locator(".gn-switch")).ToBeHiddenAsync();
            await Assertions.Expect(games).ToBeVisibleAsync();
            await Assertions.Expect(who).ToBeVisibleAsync();
            var beside = await page.EvaluateAsync<bool>(
                "() => { const a = document.querySelector('.gn-games').getBoundingClientRect(), b = document.querySelector('.gn-who').getBoundingClientRect(); return a.right <= b.left + 1 && a.top < b.bottom; }");
            Assert.True(beside, "The games and Who's coming are not side by side.");
        }
        else
        {
            var show = page.GetByRole(AriaRole.Group, new() { Name = "Show" });
            await Assertions.Expect(show.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games \\(") })).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(games).ToBeVisibleAsync();
            await Assertions.Expect(who).ToBeHiddenAsync();
            await show.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }).ClickAsync();
            await Assertions.Expect(who).ToBeVisibleAsync();
            await Assertions.Expect(games).ToBeHiddenAsync();
        }

        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"), "The page scrolls sideways.");
    }

    [Fact]
    public async Task On_a_phone_Im_coming_is_in_the_first_screen()
    {
        // FR-305-1: "I'm coming" is in the hero, above the fold at 390 px.
        var page = await PageAsync(390, 844);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        var coming = page.Locator(".gn-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" });
        await Assertions.Expect(coming).ToBeVisibleAsync();
        var bottom = await coming.EvaluateAsync<double>("e => e.getBoundingClientRect().bottom + window.scrollY");
        Assert.True(bottom <= 844, $"\"I'm coming\" ends {bottom}px down, below the first screen.");
    }

    [Fact]
    public async Task The_switch_and_filters_are_remembered_after_a_reload_and_blocked_storage_shows_the_default()
    {
        // FR-305-3, FR-101-3: remembered in this browser, per club and page; a filter hiding every game says
        // "Nothing matches" with Clear filters; blocked storage gives the default view.
        var page = await PageAsync(390, 844);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await page.Locator("#gn-search").FillAsync("zzz-nothing");
        await Assertions.Expect(page.GetByText("Nothing matches.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Clear filters" }).ClickAsync();
        await Assertions.Expect(page.Locator("ul.games > li").First).ToBeVisibleAsync();
        var people = page.GetByRole(AriaRole.Group, new() { Name = "Show" }).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") });
        await people.ClickAsync();
        await Assertions.Expect(people).ToHaveAttributeAsync("aria-pressed", "true");
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Show" }).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(page.Locator(".gn-who")).ToBeVisibleAsync();

        // A filter chosen on desktop stays chosen after a reload.
        var desk = await PageAsync(1280, 900);
        await desk.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(desk);
        var complexity = GameTypeJourneyTests.Field(desk.Locator(".finder").First, "Complexity").Locator("details.filter");
        await complexity.Locator("summary").ClickAsync();
        var choice = complexity.GetByRole(AriaRole.Button).First;
        var name = (await choice.TextContentAsync())!.Trim();
        name = name[..name.LastIndexOf(' ')].Trim();
        await choice.ClickAsync();
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = $"Remove filter {name}" })).ToBeVisibleAsync();
        await desk.ReloadAsync();
        await Live(desk);
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = $"Remove filter {name}" })).ToBeVisibleAsync();
        await desk.GetByRole(AriaRole.Button, new() { Name = $"Remove filter {name}" }).ClickAsync();

        var blocked = await app.Browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new() { Width = 390, Height = 844 }, IsMobile = true, HasTouch = true });
        await blocked.AddInitScriptAsync("Object.defineProperty(window, 'localStorage', { get() { throw new DOMException('blocked', 'SecurityError'); } });");
        var other = await blocked.NewPageAsync();
        await other.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(other);
        await Assertions.Expect(other.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games \\(") })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(other.Locator("ul.games > li").First).ToBeVisibleAsync();
        await other.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }).ClickAsync();
        await Assertions.Expect(other.Locator(".gn-who")).ToBeVisibleAsync();
    }
    [Fact]
    public async Task On_a_phone_a_game_row_picks_1st_2nd_or_3rd_and_who_shows_the_card()
    {
        // Board 1c: compact game rows with 1st, 2nd and 3rd through the existing picks operation, and a "who" expansion.
        var page = await PageAsync(390, 844);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAsync(page, "Rowpicker");
        await page.WaitForURLAsync(new Regex("/picks/"));
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        var row = page.Locator("li.gn-game").Filter(new() { HasText = "Azul" }).First;
        await row.GetByRole(AriaRole.Button, new() { Name = "1st pick: Azul" }).ClickAsync();
        await Assertions.Expect(row.GetByRole(AriaRole.Button, new() { Name = "1st pick: Azul" })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(page.GetByRole(AriaRole.Complementary, new() { Name = "Your picks" })).ToContainTextAsync("Azul");

        var card = row.Locator(".gn-card");
        await Assertions.Expect(card).ToBeHiddenAsync();
        await row.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who picked Azul") }).ClickAsync();
        await Assertions.Expect(card).ToBeVisibleAsync();
        await Assertions.Expect(card).ToContainTextAsync("Rowpicker");
    }
    [Theory]
    [InlineData(390, 844)]
    [InlineData(320, 568)]
    public async Task Picking_3rd_then_1st_then_2nd_leaves_every_row_where_it_was_and_the_bar_lists_them_in_order(int width, int height)
    {
        // Board 1c: nothing moves under the finger while picking; the picks bar lists the picks in order.
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAsync(page, $"Rowkeeper{width}");
        await page.WaitForURLAsync(new Regex("/picks/"));
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        var names = page.Locator("li.gn-game .gn-row-name");
        var before = await names.AllTextContentsAsync();
        var (a, b, c) = (before[0], before[1], before[2]);
        foreach (var (game, rank) in new[] { (c, "3rd"), (a, "1st"), (b, "2nd") })
        {
            var pick = page.GetByRole(AriaRole.Button, new() { Name = $"{rank} pick: {game}", Exact = true });
            await pick.ClickAsync();
            // A ballot is an ordered list with no gaps, so a 3rd pick made first stands as 1st until 1st and 2nd are made.
            await Assertions.Expect(page.Locator("li.gn-game").Filter(new() { HasText = game }).First.Locator(".rank[aria-pressed=true]")).ToHaveCountAsync(1);
            Assert.Equal(before, await names.AllTextContentsAsync());
        }

        await Assertions.Expect(page.GetByRole(AriaRole.Complementary, new() { Name = "Your picks" }).Locator(".gn-bar-sum"))
            .ToHaveTextAsync($"1 {a} · 2 {b} · 3 {c}");
        Assert.Equal(before, await names.AllTextContentsAsync());
        await MyPagesTests.NoSideScrollAsync(page);
    }

    private static async Task AssertFixedToBottom(IPage page, ILocator bar)
    {
        await Assertions.Expect(bar).ToBeVisibleAsync();
        Assert.Equal("fixed", await bar.EvaluateAsync<string>("e => getComputedStyle(e).position"));
        await page.Mouse.WheelAsync(0, 2000);
        var bottom = await bar.EvaluateAsync<double>("e => Math.abs(e.getBoundingClientRect().bottom - window.innerHeight)");
        Assert.True(bottom < 2, $"The picks bar is {bottom}px off the bottom.");
    }

    [Fact]
    public async Task A_host_turns_table_teach_on_for_their_table_and_back_to_the_clubs_policy()
    {
        var night = (await UpcomingAsync())[1];
        var page = await PageAsync(1280, 900);
        await JoinAndHost(page, app.ClubLinkPath + "/nights/" + night.Id.Value, "Teachhost");
        await NominateAsync(page, "Azul");
        var item = page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Azul" });
        var toggle = item.GetByRole(AriaRole.Switch, new() { Name = "Table teach at my Azul table" });
        await Assertions.Expect(item).ToContainTextAsync(new Regex("The club's policy: (on|off)\\."));
        var byDefault = await toggle.IsCheckedAsync();
        await toggle.ClickAsync();
        await Assertions.Expect(item).ToContainTextAsync("Your choice for this table.");
        await Assertions.Expect(toggle).ToBeCheckedAsync(new() { Checked = !byDefault });
        await item.GetByRole(AriaRole.Button, new() { Name = "Use the club's policy" }).ClickAsync();
        await Assertions.Expect(item).ToContainTextAsync(new Regex("The club's policy: (on|off)\\."));
        await Assertions.Expect(toggle).ToBeCheckedAsync(new() { Checked = byDefault });
    }

    [Fact]
    public async Task The_old_hosting_address_opens_the_night_page_with_hosting_shown()
    {
        var night = (await UpcomingAsync())[1];
        var page = await PageAsync(1280, 900);
        await JoinAndHost(page, app.ClubLinkPath + "/nights/" + night.Id.Value, "Oldaddress");
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + night.Id.Value + "/host");
        await page.WaitForURLAsync(new Regex($"/nights/{night.Id.Value}\\?host=1$"));
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your games (0 of 3)" })).ToBeVisibleAsync(new() { Timeout = 15000 });
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task A_person_votes_from_the_night_page_on_the_vote_screen(int width, int height)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAsync(page, $"Voter{width}");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = $"Voter{width}'s picks", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^Game night, ") })).ToBeVisibleAsync();
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" }).ClickAsync();
        await Shot(page, $"vote-{width}.png");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText($"Voter{width}'s picks saved.")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator("tr.me")).ToContainTextAsync("Azul");
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_nights_list_shows_each_night_as_a_card_with_its_phase_and_tags(int width, int height)
    {
        var nights = await UpcomingAsync();
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Live(page);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Nights", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Open now" })).ToBeVisibleAsync();
        var first = page.GetByRole(AriaRole.Article, new() { Name = When(nights[0]) });
        // Board 17c: a tag, the date, "[Venue], 19:00 · n coming", then "I'm coming" and "Open night"; no Help box or phase pills.
        await Assertions.Expect(first).ToContainTextAsync(new Regex("Open now|Next night"));
        await Assertions.Expect(first).ToContainTextAsync(new Regex(", \\d\\d:\\d\\d · \\d+ coming"));
        await Assertions.Expect(first.GetByRole(AriaRole.Button, new() { Name = $"I'm coming: {When(nights[0])}" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Note).Filter(new() { HasText = "Help:" })).ToHaveCountAsync(0);
        var second = page.GetByRole(AriaRole.Article, new() { Name = When(nights[1]) });
        await Assertions.Expect(second).Not.ToContainTextAsync("Host call open");
        await Shot(page, $"nights-{width}.png");

        await second.GetByRole(AriaRole.Link, new() { Name = $"Open night: {When(nights[1])}" }).ClickAsync();
        await page.WaitForURLAsync(new Regex($"/nights/{nights[1].Id.Value}$"));
    }

    private async Task JoinAndHost(IPage page, string path, string name)
    {
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await JoinStep.AddNameAsync(page, name);
        await page.WaitForURLAsync(new Regex("/picks/"));
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Host games for ") })).ToBeVisibleAsync();
    }

    private static Task Live(IPage page) => Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("NIGHT_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = true });
        }
    }
}

/// <summary>FR-101-2: on the seeded club (43 coming), Who's coming shows the first 25 people, then "Show all".</summary>
[Collection(AccessibilityAppCollection.Name)]
public class NightPageLongListTests(AccessibilityApp app)
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(390, 844)]
    public async Task Whos_coming_shows_the_first_25_then_show_all(int width, int height)
    {
        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + AccessibilityTests.Resolve(app, "{night}"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        if (phone)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }).ClickAsync();
        }

        var rows = page.Locator(".gn-who table.picks tbody tr");
        await Assertions.Expect(rows).ToHaveCountAsync(25);
        var all = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^Show all \d+$") });
        var total = int.Parse((await all.TextContentAsync())!.Split(' ')[^1], CultureInfo.InvariantCulture);
        Assert.True(total > 25, $"Only {total} coming.");
        await all.ClickAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(total);
        await Assertions.Expect(all).ToHaveCountAsync(0);
    }
}
