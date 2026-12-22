using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>Saves a screen beside its approved board, for the design check, when AUDIT_SHOTS names a folder.</summary>
internal static class BoardShots
{
    /// <param name="page">The screen, in the state to show.</param>
    /// <param name="board">The board's path under docs/design-canvas.</param>
    /// <param name="frame">The part of the board that draws it.</param>
    /// <param name="name">The file's name, without the width.</param>
    /// <param name="whole">The whole page, not only what is on screen.</param>
    /// <param name="open">The key of a sheet the board's frame shows open.</param>
    public static async Task BesideAsync(IPage page, string board, Func<IPage, ILocator> frame, string name, string? open = null, bool whole = false)
    {
        if (Environment.GetEnvironmentVariable("AUDIT_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var width = page.ViewportSize!.Width;
        var browser = page.Context.Browser!;
        var drawn = await (await browser.NewContextAsync(new() { ViewportSize = new() { Width = 1500, Height = 1000 } })).NewPageAsync();
        await drawn.GotoAsync(Board(board));
        var part = frame(drawn);
        if (open is not null)
        {
            await part.EvaluateAsync("(f, k) => { const o = f.querySelector(`[data-gk-k=\"${k}\"]`); if (o) o.hidden = false; }", open);
        }

        var left = Convert.ToBase64String(await part.ScreenshotAsync());
        var right = Convert.ToBase64String(await page.ScreenshotAsync(new() { FullPage = whole }));
        var side = await (await browser.NewContextAsync(new() { ViewportSize = new() { Width = (width < 768 ? 390 : 1280) + width + 60, Height = 400 } })).NewPageAsync();
        await side.SetContentAsync($"<body style=\"margin:0;font:600 14px sans-serif;display:flex;gap:20px;padding:10px;align-items:flex-start\"><figure style=\"margin:0\"><figcaption>Board</figcaption><img src=\"data:image/png;base64,{left}\"></figure><figure style=\"margin:0\"><figcaption>Built, {width}</figcaption><img src=\"data:image/png;base64,{right}\"></figure></body>");
        await side.ScreenshotAsync(new() { Path = Path.Combine(folder, $"{name}-{width}.png"), FullPage = true });
        await side.Context.CloseAsync();
        await drawn.Context.CloseAsync();
    }

    private static string Board(string path, [System.Runtime.CompilerServices.CallerFilePath] string here = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(here)!);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs", "design-canvas")))
        {
            dir = dir.Parent;
        }

        return new Uri(Path.Combine(dir!.FullName, "docs", "design-canvas", path)).AbsoluteUri;
    }
}