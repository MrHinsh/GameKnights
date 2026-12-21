using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// My picks beside its board (docs/design-canvas/selection/participant-choice/ranked-choice/MyPicks.html) at 390, 320
/// and 1280: three picks in order, OK and Not for me, saved as you go; Not for me hidden until "Show Not for me (n)";
/// "who (n)" a sheet on a phone and a pop-over on desktop. No element past the viewport's right edge in any state.
/// Set AUDIT_SHOTS to a folder to save each state as the board frame and the build side by side (MyPicks-{state}-{width}.png).
/// </summary>
[Collection(AppCollection.Name)]
public class MyPicksBoardAuditTests(RunningApp app)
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
        var right = Convert.ToBase64String(await page.ScreenshotAsync(new() { FullPage = true }));
        var side = await (await page.Context.Browser!.NewContextAsync(new() { ViewportSize = new() { Width = (width < 768 ? 390 : 1280) + width + 60, Height = 400 } })).NewPageAsync();
        await side.SetContentAsync($"<body style=\"margin:0;font:600 14px sans-serif;display:flex;gap:20px;padding:10px;align-items:flex-start\"><figure style=\"margin:0\"><figcaption>Board</figcaption><img src=\"data:image/png;base64,{left}\"></figure><figure style=\"margin:0\"><figcaption>Build {width}</figcaption><img src=\"data:image/png;base64,{right}\"></figure></body>");
        await side.ScreenshotAsync(new() { Path = Path.Combine(folder, $"{name}-{width}.png"), FullPage = true });
        await side.Context.CloseAsync();
    }

    private static Task SavedAsync(IPage page) => Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Saved");

    [Theory]
    [InlineData(390, 844)]
    [InlineData(320, 700)]
    [InlineData(1280, 900)]
    public async Task My_picks_matches_its_board_and_saves_as_you_go(int width, int height)
    {
        var phone = width < 768;
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone })).NewPageAsync();
        var board = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1500, Height = 1000 } })).NewPageAsync();
        await board.GotoAsync(Board("selection/participant-choice/ranked-choice/MyPicks.html"));

        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await JoinStep.AddNameAndPickAsync(page, $"Picker{width}");
        await page.WaitForURLAsync(new Regex("/picks/"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("My picks");

        // Three picks in order, one OK and two Not for me, each saved as it is made.
        var picks = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Pick: ") });
        var names = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var pick = picks.First;
            names.Add((await pick.GetAttributeAsync("aria-label"))!["Pick: ".Length..]);
            await pick.ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Picked {(i == 0 ? "1st" : i == 1 ? "2nd" : "3rd")}: {names[i]}" })).ToBeVisibleAsync();
            await SavedAsync(page);
        }

        // With 3 picks, Pick is greyed with the hint; "Do you know these games?" asks about each pick.
        await Assertions.Expect(page.GetByText("You have 3 picks. Remove one to pick another.")).ToBeVisibleAsync();
        await Assertions.Expect(picks.First).ToBeDisabledAsync();
        var teach = page.GetByRole(AriaRole.Region, new() { Name = "Do you know these games?" });
        await Assertions.Expect(teach.GetByRole(AriaRole.Group)).ToHaveCountAsync(3);
        await Assertions.Expect(teach.GetByRole(AriaRole.Group).First.GetByRole(AriaRole.Button)).ToHaveTextAsync(["I know it", "I need a teach"]);
        // The name, underlined with dots, carries the BGG mechanism and type.
        await Assertions.Expect(page.Locator("li.np-game .mp-name").First).ToHaveAttributeAsync("title", new Regex(" game\\."));

        await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^OK: ") }).Nth(3).ClickAsync();
        await SavedAsync(page);
        foreach (var n in new[] { 4, 4 })
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not for me: ") }).Nth(n).ClickAsync();
            await SavedAsync(page);
        }

        var ranked = page.GetByRole(AriaRole.List, new() { Name = "Your ranked picks" });
        await Assertions.Expect(ranked.Locator("li")).ToHaveCountAsync(3);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Show Not for me (2)" })).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 0, width), "MyPicks-1-democracy", width);

        // "Show Not for me (2)" lists them; the link then reads "Hide Not for me".
        await page.GetByRole(AriaRole.Button, new() { Name = "Show Not for me (2)" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Hide Not for me" })).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 1, width), "MyPicks-2-show-not-for-me", width);

        // "who (n)" on a game: a sheet on a phone, a pop-over on desktop.
        await page.Locator("li.np-game").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who picked ") }).First.ClickAsync();
        var who = page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex(@"^Who picked .+ \(\d+\)$") });
        await Assertions.Expect(who).ToBeVisibleAsync();
        await ShotAsync(page, await FrameAsync(board, 3, width, "who"), "MyPicks-4-who-picked", width);
        await who.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();

        // Saved as you go: the picks are there after a reload, in order; ↑ reorders and saves.
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(ranked.Locator("li")).ToHaveCountAsync(3);
        await Assertions.Expect(ranked.Locator("li").First).ToContainTextAsync(names[0]);
        await page.GetByRole(AriaRole.Button, new() { Name = $"Move {names[1]} up" }).ClickAsync();
        await SavedAsync(page);
        await page.ReloadAsync();
        await Assertions.Expect(ranked.Locator("li").First).ToContainTextAsync(names[1]);

        // The back link returns to the Night page.
        await page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^← Back to ") }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/nights/[^/]+(\\?.*)?$"));
    }
}
