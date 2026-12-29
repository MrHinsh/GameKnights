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

    /// <summary>
    /// NightPage.html: "I'm coming" signs you up and My picks is reached by "Pick your games →" after. Someone who isn't
    /// coming and opens My picks by its link is not signed up by opening it; "I'm coming" then signs them up.
    /// </summary>
    [Fact]
    public async Task Opening_My_picks_by_link_signs_nobody_up_and_Im_coming_does()
    {
        var page = await PageAsync(1280, 900);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAndPickAsync(page, "Linkopener");
        await page.WaitForURLAsync(new Regex("/picks/"));
        var picks = page.Url;

        // Withdraw, then open My picks again by its link: still not coming.
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Can't come?" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = "Can't come?" }).GetByRole(AriaRole.Button, new() { Name = "Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        await page.GotoAsync(picks);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Pick: ") }).First).ToBeVisibleAsync();
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".np-hero")).Not.ToContainTextAsync("You're coming ✓");

        // "I'm coming" signs them up and stays on the Night page with "You're coming ✓" and "Pick your games →" (FR-305-1/2).
        await page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync();
        await Assertions.Expect(page.Locator(".np-hero")).ToContainTextAsync("You're coming ✓");
        Assert.DoesNotContain("/picks/", page.Url, StringComparison.Ordinal);
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Link, new() { Name = "Pick your games →" })).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task The_night_page_shows_the_hero_phases_places_who_is_coming_and_the_club_link(int width, int height)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        // NightPage.html: one phase pill, with its close time or "until an organiser closes it", and "n coming".
        await Assertions.Expect(page.Locator(".np-phase")).ToHaveCountAsync(1);
        await Assertions.Expect(page.Locator(".np-phase")).ToHaveTextAsync(new Regex("^Voting open · (closes|until an organiser closes it)"));
        await Assertions.Expect(page.Locator(".np-hero")).ToContainTextAsync(new Regex(@"\d+ coming"));

        // "I'm coming" in the hero; Who's coming, then Games offered beside it on desktop or behind the switch on a phone.
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" })).ToBeVisibleAsync();
        if (width >= 768)
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Who's coming" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Games offered" })).ToBeVisibleAsync();
        }
        else
        {
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered \\(") })).ToBeVisibleAsync();
        }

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
        await first.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        await first.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" }).ClickAsync();
        await Assertions.Expect(first.GetByRole(AriaRole.List, new() { Name = "Your nominations" })).ToContainTextAsync("Carcassonne");

        // A second host, hosting on the same page, sees the first host's game and who hosts it.
        var page = await PageAsync(width, height);
        await JoinAndHost(page, path, $"Hostsecond{width}");
        var offered = page.Locator(".np-games");
        await JoinStep.ShowGamesAsync(page); // on a phone, Games offered is the second tab, below the Host games part
        await Assertions.Expect(offered.GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Carcassonne" })).ToContainTextAsync($"Hostfirst{width}");

        // Expansions are never listed as games to host.
        // Typed and searched with Enter straight away, without leaving the field (retest of 0.0.357: Search stayed
        // disabled and Enter did nothing until the field lost focus).
        var find = page.GetByLabel("Game name or BoardGameGeek link");
        await find.PressSequentiallyAsync("Cascadia");
        // Search is the desktop button (HostGames.html draws none on a phone, where Enter searches); either way it is ready.
        await Assertions.Expect(page.Locator("section[aria-labelledby=find] button[type=submit]")).ToBeEnabledAsync();
        await find.PressAsync("Enter");
        var hits = page.GetByRole(AriaRole.List, new() { Name = "Search results" });
        await Assertions.Expect(hits).ToContainTextAsync("Cascadia");
        await Assertions.Expect(hits).Not.ToContainTextAsync("Landmarks");

        // Not on BGG: the host adds it with its details; its card shows them, with a placeholder for its picture.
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
        await Assertions.Expect(mine).ToContainTextAsync("2–5 players");
        await Assertions.Expect(page.Locator(".np-hero")).ToBeVisibleAsync();
        await Assertions.Expect(offered.GetByRole(AriaRole.Listitem).Filter(new() { HasText = name })).ToContainTextAsync("2–5 players");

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
        await first.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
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
        // The line under it is true of a link just added as well as one from another night.
        await Assertions.Expect(item.GetByText("Tutorial video added. Change it if there's a better one.", new() { Exact = true })).ToBeVisibleAsync();

        // The next host to offer it gets the link prefilled, and their change becomes the game's.
        var second = await PageAsync(1280, 900);
        await JoinAndHost(second, path, "Tutorsecond");
        await NominateAsync(second, "Splendor");
        var theirItem = second.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Splendor" });
        var theirs = theirItem.GetByLabel("Tutorial link");
        await Assertions.Expect(theirs).ToHaveValueAsync("https://example.test/splendor-1");
        await Assertions.Expect(theirItem.GetByText("Tutorial video added. Change it if there's a better one.", new() { Exact = true })).ToBeVisibleAsync();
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

        // After a reload the host's field still has it.
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Hosting · 1 ✓" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Carcassonne" })
            .GetByLabel("Tutorial link")).ToHaveValueAsync("https://example.test/carcassonne-howto");
    }

    private static async Task NominateAsync(IPage page, string game)
    {
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync(game);
        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        await page.GetByRole(AriaRole.Button, new() { Name = $"Nominate {game}" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Your nominations" })).ToContainTextAsync(game);
    }

    [Fact]
    public async Task On_a_phone_the_ranking_tops_the_games_and_whos_coming_fits_with_no_sideways_scroll()
    {
        var page = await PageAsync(375, 812);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAndPickAsync(page, "Phonebar");

        // My picks (MyPicks.html): the picks in order at the top, part of the page, never laid over the games.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
        Assert.NotEqual("fixed", await page.Locator(".mp-mine").First.EvaluateAsync<string>("e => getComputedStyle(e).position"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.querySelector('.mp-mine').getBoundingClientRect().top < document.querySelector('.mp-games').getBoundingClientRect().top"), "The picks should top the games on a phone.");
        await Shot(page, "vote-bar-375.png");

        // The Night page: no picks bar; on a phone Who's coming is a list of cards, one a person, never a wide table.
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Complementary, new() { Name = "Your picks" })).ToHaveCountAsync(0);
        var people = page.Locator(".np-who ul.np-list");
        await Assertions.Expect(people).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".np-who table")).ToBeHiddenAsync();
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"), "The page scrolls sideways.");
        Assert.True(await people.EvaluateAsync<bool>("t => t.scrollWidth <= t.parentElement.clientWidth + 1"), "Who's coming is wider than the screen.");
        await Shot(page, "night-bar-375.png");
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public async Task On_desktop_the_games_and_whos_coming_sit_side_by_side_and_on_a_phone_a_switch_shows_one(int width, int height)
    {
        // NightPage.html: side by side on desktop, Who's coming first; a phone opens on Who's coming, Games offered one tap away.
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        var games = page.Locator(".np-games");
        var who = page.Locator(".np-who");
        await Assertions.Expect(page.Locator(".np-hero")).ToBeVisibleAsync();
        await Shot(page, $"whoscoming-{width}.png");
        if (width >= 768)
        {
            await Assertions.Expect(page.Locator(".np-seg")).ToBeHiddenAsync();
            await Assertions.Expect(games).ToBeVisibleAsync();
            await Assertions.Expect(who).ToBeVisibleAsync();
            var beside = await page.EvaluateAsync<bool>(
                "() => { const a = document.querySelector('.np-who').getBoundingClientRect(), b = document.querySelector('.np-games').getBoundingClientRect(); return a.right <= b.left + 1 && a.top < b.bottom; }");
            Assert.True(beside, "The games and Who's coming are not side by side.");
        }
        else
        {
            var show = page.GetByRole(AriaRole.Group, new() { Name = "Show" });
            await Assertions.Expect(show.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") })).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(who).ToBeVisibleAsync();
            await Assertions.Expect(games).ToBeHiddenAsync();
            await show.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered \\(") }).ClickAsync();
            await Assertions.Expect(games).ToBeVisibleAsync();
            await Assertions.Expect(who).ToBeHiddenAsync();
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
        var coming = page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" });
        await Assertions.Expect(coming).ToBeVisibleAsync();
        var bottom = await coming.EvaluateAsync<double>("e => e.getBoundingClientRect().bottom + window.scrollY");
        Assert.True(bottom <= 844, $"\"I'm coming\" ends {bottom}px down, below the first screen.");
    }

    [Fact]
    public async Task The_switch_and_filters_are_remembered_after_a_reload_and_blocked_storage_shows_the_default()
    {
        // FR-101-3: the filters are remembered in this browser, per club and page; a search hiding every game says
        // "Nothing matches" with Clear filters; blocked storage gives the default view. A phone always opens on Who's coming.
        var page = await PageAsync(390, 844);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered \\(") }).ClickAsync();
        await page.Locator("#gn-search").FillAsync("zzz-nothing");
        await Assertions.Expect(page.GetByText("Nothing matches.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Clear filters" }).ClickAsync();
        await Assertions.Expect(page.Locator("li.np-game").First).ToBeVisibleAsync();
        await page.ReloadAsync();
        await Live(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Show" }).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(page.Locator(".np-who")).ToBeVisibleAsync();

        // A filter chosen on desktop stays chosen after a reload.
        var desk = await PageAsync(1280, 900);
        await desk.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(desk);
        await desk.GetByRole(AriaRole.Button, new() { Name = "Complexity ▾" }).ClickAsync();
        await desk.GetByRole(AriaRole.Dialog, new() { Name = "Complexity" }).GetByLabel("Light (1–2)").CheckAsync();
        await desk.GetByRole(AriaRole.Dialog, new() { Name = "Complexity" }).GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = "Remove Light" })).ToBeVisibleAsync();
        await desk.ReloadAsync();
        await Live(desk);
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = "Remove Light" })).ToBeVisibleAsync();
        await desk.GetByRole(AriaRole.Button, new() { Name = "Remove Light" }).ClickAsync();

        // My picks remembers its own filters too (FR-101-3), and on a phone its Filters button counts them ("Filters · n").
        await JoinStep.AddNameAndPickAsync(desk, "Rememberer");
        await desk.WaitForURLAsync(new Regex("/picks/"));
        // Enhanced navigation changes the address before it swaps the page: until My picks' own page is in, the Night
        // page (its live marker and its Complexity chip) is still there.
        await Assertions.Expect(desk.Locator(".mp-page")).ToBeAttachedAsync();
        await Assertions.Expect(desk.Locator("[data-live=true]")).ToBeAttachedAsync();
        await desk.GetByRole(AriaRole.Button, new() { Name = "Complexity ▾" }).ClickAsync();
        await desk.GetByRole(AriaRole.Dialog, new() { Name = "Complexity" }).GetByLabel("Light (1–2)").CheckAsync();
        await desk.GetByRole(AriaRole.Dialog, new() { Name = "Complexity" }).GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = "Remove Light" })).ToBeVisibleAsync();
        await desk.ReloadAsync();
        await Assertions.Expect(desk.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = "Remove Light" })).ToBeVisibleAsync();
        await desk.SetViewportSizeAsync(390, 844);
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = "Filters · 1" })).ToBeVisibleAsync();
        await desk.GetByRole(AriaRole.Button, new() { Name = "Remove Light" }).ClickAsync();
        await Assertions.Expect(desk.GetByRole(AriaRole.Button, new() { Name = "Filters", Exact = true })).ToBeVisibleAsync();

        var blocked = await app.Browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new() { Width = 390, Height = 844 }, IsMobile = true, HasTouch = true });
        await blocked.AddInitScriptAsync("Object.defineProperty(window, 'localStorage', { get() { throw new DOMException('blocked', 'SecurityError'); } });");
        var other = await blocked.NewPageAsync();
        await other.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(other);
        await Assertions.Expect(other.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") })).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(other.Locator(".np-who")).ToBeVisibleAsync();
        await other.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games offered \\(") }).ClickAsync();
        await Assertions.Expect(other.Locator("li.np-game").First).ToBeVisibleAsync();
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
    public async Task A_person_votes_from_the_night_page_on_my_picks(int width, int height)
    {
        var page = await PageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await JoinStep.AddNameAndPickAsync(page, $"Voter{width}");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^← Back to ") })).ToBeVisibleAsync();
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Azul" }).ClickAsync();
        await Shot(page, $"vote-{width}.png");
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page.GetByText($"Voter{width}'s picks saved.")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator(width < 768 ? ".np-person.np-me" : "tr.np-me")).ToContainTextAsync("Azul");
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
        // NightsList.dc.html: "Open now" and "Scheduled" headings on desktop only.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Open now" })).ToHaveCountAsync(width < 768 ? 0 : 1);
        var first = page.GetByRole(AriaRole.Article, new() { Name = When(nights[0]) });
        // NightsList.dc.html: a tag, the date, "18:30–22:30 · [Venue]", the phase and count pills, then "I'm coming" and "Open this night"; the one Help note under the heading.
        await Assertions.Expect(first).ToContainTextAsync(new Regex("Open now|Next night"));
        await Assertions.Expect(first).ToContainTextAsync(new Regex("\\d\\d:\\d\\d–\\d\\d:\\d\\d · .*\\d+ coming"));
        await Assertions.Expect(first.GetByRole(AriaRole.Button, new() { Name = $"I'm coming: {When(nights[0])}" })).ToBeVisibleAsync();
        // Drawn closed: it opens on a tap.
        await page.Locator(".nl-help summary").ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Note).Filter(new() { HasText = "Help:" })).ToHaveTextAsync("Help: Every coming night of the club. Tap I'm coming to sign up, or open a night to pick your games and see who's coming. You don't need an account.");
        var second = page.GetByRole(AriaRole.Article, new() { Name = When(nights[1]) });
        await Assertions.Expect(second).Not.ToContainTextAsync("Host call open");
        await Assertions.Expect(first.Locator(".nl-phase")).ToHaveTextAsync(new Regex("^(Voting|Nominations) open · "));
        await Shot(page, $"nights-{width}.png");

        await second.GetByRole(AriaRole.Link, new() { Name = $"Open this night: {When(nights[1])}" }).ClickAsync();
        await page.WaitForURLAsync(new Regex($"/nights/{nights[1].Id.Value}$"));
    }

    private async Task JoinAndHost(IPage page, string path, string name)
    {
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await JoinStep.AddNameAsync(page, name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Your games \\(") })).ToBeVisibleAsync();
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

/// <summary>The compact list: on the seeded club (43 coming), Who's coming shows 25 on a phone and 50 on desktop, then "Showing n of N" and "Show more".</summary>
[Collection(AccessibilityAppCollection.Name)]
public class NightPageLongListTests(AccessibilityApp app)
{
    /// <summary>NightPage.html draws 25 on a phone and 50 on desktop, then "Showing k of n" and "Show more" (the board wins over FR-305-11's wording).</summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(390, 844)]
    public async Task Whos_coming_shows_25_on_a_phone_or_50_on_desktop_then_show_more(int width, int height)
    {
        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        // #113: the club starts on Sheet view; this is the Night page's list.
        await page.GotoAsync(app.BaseUrl + AccessibilityTests.Resolve(app, "{night}") + "?view=guided");
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        if (phone)
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }).ClickAsync();
        }

        var rows = page.Locator(phone ? ".np-who li.np-person" : ".np-who table.np-table tbody tr");
        var total = int.Parse(Regex.Match((await (phone ? page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who's coming \\(") }) : page.Locator(".np-who .np-desk-only").First).TextContentAsync()) ?? "", @"\((\d+)\)").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.True(total > 25, $"Only {total} coming.");
        var size = phone ? 25 : 50;
        await Assertions.Expect(rows).ToHaveCountAsync(Math.Min(total, size));
        var more = page.Locator(".np-who").GetByRole(AriaRole.Button, new() { Name = "Show more" });
        if (total > size)
        {
            await Assertions.Expect(page.Locator(".np-who").GetByText($"Showing {size} of {total}")).ToBeVisibleAsync();
            await more.ClickAsync();
            await Assertions.Expect(rows).ToHaveCountAsync(Math.Min(total, size * 2));
        }
        else
        {
            await Assertions.Expect(page.Locator(".np-who").GetByRole(AriaRole.Button, new() { Name = "Show more" })).ToHaveCountAsync(0);
        }
    }
}
