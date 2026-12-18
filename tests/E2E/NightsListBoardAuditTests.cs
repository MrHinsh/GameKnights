using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Nights and its Join name sheet beside boards 17c and 17d (docs/design-canvas/game-nights/core/NightsList.dc.html
/// and JoinName.dc.html) at 390, 320 and 1280: no element past the viewport's right edge in any state. Set AUDIT_SHOTS to
/// a folder to save each state as the board frame and the build side by side (Nights-{state}-{width}.png and
/// JoinSheet-{state}-{width}.png).
/// </summary>
[Collection(AppCollection.Name)]
public class NightsListBoardAuditTests(RunningApp app)
{
    private static string Board(string file, [System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "design-canvas")))
        {
            dir = dir.Parent;
        }

        return new Uri(Path.Combine(dir!.FullName, "docs", "design-canvas", "game-nights", "core", file)).AbsoluteUri;
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(320, 700)]
    [InlineData(1280, 900)]
    public async Task Nights_and_the_join_sheet_match_boards_17c_and_17d_without_overflow(int width, int height)
    {
        var phone = width < 768;
        var context = await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height }, IsMobile = phone, HasTouch = phone });
        var page = await context.NewPageAsync();
        var board = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1400, Height = 1000 } })).NewPageAsync();
        await board.GotoAsync(Board("NightsList.dc.html"));
        var frame17c = board.Locator("#board");
        var join = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1400, Height = 1000 } })).NewPageAsync();
        await join.GotoAsync(Board("JoinName.dc.html"));
        var frame17d = join.Locator("#board");

        async Task Shot(string name, ILocator frame)
        {
            var past = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('body *')].filter(e => { const r = e.getBoundingClientRect(); return r.width > 0 && r.right > document.documentElement.clientWidth + 0.5; }).map(e => e.tagName + '.' + e.className)");
            Assert.True(past.Length == 0, $"{name}: past the right edge: {string.Join(", ", past)}");
            if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is not { Length: > 0 } folder)
            {
                return;
            }

            Directory.CreateDirectory(folder);
            var left = Convert.ToBase64String(await frame.ScreenshotAsync());
            var right = Convert.ToBase64String(await page.ScreenshotAsync());
            var side = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 400 + width + 60, Height = 400 } })).NewPageAsync();
            await side.SetContentAsync($"<body style=\"margin:0;font:600 14px sans-serif;display:flex;gap:20px;padding:10px;align-items:flex-start\"><figure style=\"margin:0\"><figcaption>Board</figcaption><img src=\"data:image/png;base64,{left}\"></figure><figure style=\"margin:0\"><figcaption>Build {width}</figcaption><img src=\"data:image/png;base64,{right}\"></figure></body>");
            await side.ScreenshotAsync(new() { Path = Path.Combine(folder, $"{name}-{width}.png"), FullPage = true });
            await side.Context.CloseAsync();
        }

        // A club name of its own, not coming to any night yet, to pick and confirm.
        var link = app.ClubLinkPath.Split('/')[^1];
        using (var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) })
        {
            using var _ = await http.PostAsync(new Uri($"/api/n/{link}/people", UriKind.Relative), System.Net.Http.Json.JsonContent.Create(new { name = $"Quilla Audit{width}" }), TestContext.Current.CancellationToken);
        }

        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Shot("Nights-no-name", frame17c);

        // 17c: "I'm coming" on a card with no name opens the sheet (main's board 17c is drawn in one state: no clicks on it).
        var sheet = await JoinStep.NightsSheetAsync(page);
        await Shot("JoinSheet-open", frame17c);

        // 17d: the field's suggestions, then the confirm step.
        var field = sheet.GetByRole(AriaRole.Combobox, new() { Name = "Your name" });
        await field.FillAsync($"Quilla Audit{width}");
        await Assertions.Expect(sheet.GetByRole(AriaRole.Listbox)).ToBeVisibleAsync();
        await Assertions.Expect(sheet.GetByText(new System.Text.RegularExpressions.Regex("in the club match$|has that name yet$"))).ToBeVisibleAsync();
        await Shot("JoinSheet-suggestions", frame17d);

        await sheet.GetByRole(AriaRole.Option).Filter(new() { HasText = $"Quilla Audit{width}" }).First.ClickAsync();
        await Assertions.Expect(sheet.GetByRole(AriaRole.Button, new() { Name = "That's me" })).ToBeVisibleAsync();
        await Shot("JoinSheet-confirm", frame17d);

        // Signed up: the card offers "You're coming ✓" and "Pick your games →", with the 17c message and Undo.
        await sheet.GetByRole(AriaRole.Button, new() { Name = "That's me" }).ClickAsync();
        await Assertions.Expect(page.Locator(".nl-toast")).ToContainTextAsync($"Quilla, you're coming on ");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Change: ") }).First).ToHaveAttributeAsync("href", new System.Text.RegularExpressions.Regex("/nights/"));
        await Shot("Nights-coming", frame17c);
        await page.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Undone: you're not signed up.")).ToBeVisibleAsync();
        await context.CloseAsync();
    }
}
