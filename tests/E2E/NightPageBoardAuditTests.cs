using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The Night page beside its board (docs/design-canvas/game-nights/core/NightPage.html) and the Host games part beside
/// selection/game-offering/host-picks/HostGames.html, at 390, 320 and 1280: no element past the viewport's right edge
/// in any state. Set AUDIT_SHOTS to a folder to save each state as the board frame and the build side by side
/// (NightPage-{state}-{width}.png, HostGames-{state}-{width}.png).
/// </summary>
[Collection(AppCollection.Name)]
public class NightPageBoardAuditTests(RunningApp app)
{
    private static string Board(string path, [System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "design-canvas")))
        {
            dir = dir.Parent;
        }

        return new Uri(Path.Combine(dir!.FullName, "docs", "design-canvas", path)).AbsoluteUri;
    }

    private async Task<(IPage Page, IPage Board)> OpenAsync(int width, int height, string board)
    {
        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        var boardPage = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1500, Height = 1000 } })).NewPageAsync();
        await boardPage.GotoAsync(Board(board));
        return (page, boardPage);
    }

    /// <summary>Row <paramref name="row"/> of the board (0-based, after the notes), its phone frame below 768 px, else its desktop frame; <paramref name="open"/> opens one of its overlays.</summary>
    private static async Task<ILocator> FrameAsync(IPage board, int row, int width, string? open = null)
    {
        var frame = board.Locator("section.gk-stack").Nth(row).Locator(".gk-frame").Nth(width < 768 ? 0 : 1);
        if (open is not null)
        {
            await frame.EvaluateAsync("(f, k) => { const o = f.querySelector(`[data-gk-k=\"${k}\"]`); if (o) o.hidden = false; }", open);
        }

        return frame;
    }

    private static async Task ShotAsync(IPage page, ILocator frame, string name, int width)
    {
        var past = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('body *')].filter(e => { const r = e.getBoundingClientRect(); return r.width > 0 && r.right > document.documentElement.clientWidth + 0.5; }).map(e => e.tagName + '.' + e.className)");
        Assert.True(past.Length == 0, $"{name}: past the right edge: {string.Join(", ", past)}");
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth"), $"{name}: the page scrolls sideways.");
        if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var left = Convert.ToBase64String(await frame.ScreenshotAsync());
        var right = Convert.ToBase64String(await page.ScreenshotAsync(new() { FullPage = width >= 768 }));
        var side = await (await page.Context.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = (width < 768 ? 390 : 1280) + width + 60, Height = 400 } })).NewPageAsync();
        await side.SetContentAsync($"<body style=\"margin:0;font:600 14px sans-serif;display:flex;gap:20px;padding:10px;align-items:flex-start\"><figure style=\"margin:0\"><figcaption>Board</figcaption><img src=\"data:image/png;base64,{left}\"></figure><figure style=\"margin:0\"><figcaption>Build {width}</figcaption><img src=\"data:image/png;base64,{right}\"></figure></body>");
        await side.ScreenshotAsync(new() { Path = Path.Combine(folder, $"{name}-{width}.png"), FullPage = true });
        await side.Context.CloseAsync();
    }

    private static Task Live(IPage page) => Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

    [Theory]
    [InlineData(390, 844)]
    [InlineData(320, 700)]
    [InlineData(1280, 900)]
    public async Task The_night_page_matches_its_board_in_every_state_it_can_reach(int width, int height)
    {
        var (page, board) = await OpenAsync(width, height, "game-nights/core/NightPage.html");
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);

        // 1: Who's coming, not coming yet.
        await ShotAsync(page, await FrameAsync(board, 0, width), "NightPage-1-whos-coming", width);

        // 2: Games offered with Light and Medium on, the Filters sheet (phone) or the Complexity dialog (desktop) open.
        await JoinStep.ShowGamesAsync(page);
        var filters = await JoinStep.FiltersAsync(page, "Complexity");
        await JoinStep.ChooseAsync(filters, "Light (1–2)");
        await JoinStep.ChooseAsync(filters, "Medium (2–3)");
        await ShotAsync(page, await FrameAsync(board, 1, width, width < 768 ? "fs" : "cx"), "NightPage-2-filters", width);
        await JoinStep.DoneAsync(filters);
        await ShotAsync(page, await FrameAsync(board, 1, width), "NightPage-2-filtered", width);
        // Filters in use are removable chips under the search, as GK.activeChips draws them.
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Remove Light (1–2)" })).ToHaveTextAsync("Light (1–2) ✕");
        foreach (var chip in new[] { "Remove Light", "Remove Medium" })
        {
            await page.GetByRole(AriaRole.Button, new() { Name = chip }).ClickAsync();
        }

        // 8: "Most wanted ▾" opens the shared Sort sheet.
        await page.Locator("button.np-sort:visible").ClickAsync();
        var sort = page.GetByRole(AriaRole.Dialog, new() { Name = "Sort" });
        await Assertions.Expect(sort.Locator("label")).ToHaveTextAsync(["Most wanted", "By name", "Complexity", "Playing time"]);
        await ShotAsync(page, await FrameAsync(board, 7, width, "sort"), "NightPage-8-sort", width);
        await sort.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

        // 7: "I'm coming" with no name: the Join name sheet.
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync();
        var join = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        await Assertions.Expect(join).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 6, width, "join"), "NightPage-7-join-name", width);
        await JoinStep.NewAsync(join, $"Auditor{width}");
        // JoinName.dc.html: the sheet closes on this night's Night page, not My picks.
        await Assertions.Expect(join).ToBeHiddenAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/nights/[0-9a-f-]+$"));

        // 3: Who's coming, coming.
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Live(page);
        await Assertions.Expect(page.Locator(".np-hero").GetByText("You're coming ✓")).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 2, width), "NightPage-3-coming", width);

        // 5: "who (n)" on a game.
        await JoinStep.ShowGamesAsync(page);
        await page.Locator("li.np-game").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who picked ") }).First.ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Who picked ") })).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 4, width, "who"), "NightPage-5-who-picked", width);
        await page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Who picked ") }).GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

        // 6: "Change" next to You're coming.
        await page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Change" }).ClickAsync();
        var change = page.GetByRole(AriaRole.Dialog, new() { Name = "Your place tonight" });
        await Assertions.Expect(change).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 5, width, "change"), "NightPage-6-change", width);
        await change.GetByRole(AriaRole.Button, new() { Name = "Can't come? Withdraw from this night" }).ClickAsync();
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).Or(page.Locator(".np-hero").GetByRole(AriaRole.Link, new() { Name = "I'm coming" }))).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(320, 700)]
    [InlineData(1280, 900)]
    public async Task Host_games_matches_its_board_without_overflow(int width, int height)
    {
        IReadOnlyList<GameNightDto> upcoming;
        using (var scope = app.Services.CreateScope())
        {
            upcoming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken);
        }

        var path = app.ClubLinkPath + "/nights/" + upcoming[1].Id.Value; // the Host call is open on the second night
        var (page, board) = await OpenAsync(width, height, "selection/game-offering/host-picks/HostGames.html");
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await JoinStep.AddNameAndPickAsync(page, $"Hostaudit{width}");
        await page.WaitForURLAsync(new Regex("/picks/"));
        await page.GotoAsync(app.BaseUrl + path);
        await Live(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Cascadia");
        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        await page.GetByRole(AriaRole.Button, new() { Name = "Nominate Cascadia" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Your nominations" })).ToContainTextAsync("Cascadia");
        await Assertions.Expect(page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "Hosting · 1 ✓" })).ToBeVisibleAsync();
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Azul");
        await page.GetByLabel("Game name or BoardGameGeek link").PressAsync("Enter");
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Search results" })).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 0, width), "HostGames-1-nominations-open", width);
    }
}
