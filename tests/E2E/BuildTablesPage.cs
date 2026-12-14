using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables v3 (T280; boards 16 v3 and 16b v3) as a test drives it: the tools (a row on a desktop, the Tools sheet on
/// a phone), the table cards, Not seated and "Seat at…".
/// </summary>
internal static class BuildTablesPage
{
    public static ILocator Card(IPage page, string game) =>
        page.Locator("section.bw-card:not(.preview)").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex($": {Regex.Escape(game)}$"), IncludeHidden = true }) });

    public static ILocator Cards(IPage page) => page.Locator("section.bw-card:not(.preview)");

    public static ILocator Players(ILocator card) => card.GetByRole(AriaRole.List, new() { NameRegex = new Regex("^Table \\d+ players$") });

    public static ILocator NotSeated(IPage page) => page.GetByRole(AriaRole.List, new() { Name = "Not seated", Exact = true });

    public static ILocator ToolsButton(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = "☰ Tools" });

    public static ILocator Publish(IPage page) => page.Locator("header.bw-top").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Publish") });

    /// <summary>A tool in the tool row; on a phone the Tools sheet is opened first.</summary>
    public static async Task<ILocator> ToolAsync(IPage page, string name, bool exact = false)
    {
        var tool = page.Locator("#toolrow").GetByRole(AriaRole.Button, new() { NameRegex = new Regex((exact ? "^" + Regex.Escape(name) + "$" : "^" + Regex.Escape(name))) });
        if ((page.ViewportSize?.Width ?? 1280) <= 700 && await ToolsButton(page).GetAttributeAsync("aria-expanded") != "true")
        {
            await ToolsButton(page).ClickAsync();
        }

        await Assertions.Expect(tool.First).ToBeVisibleAsync();

        return tool.First;
    }

    /// <summary>Tick a game in Games by points so it runs, then close the drawer.</summary>
    public static async Task RunAsync(IPage page, string game)
    {
        await (await ToolAsync(page, "☰ Games by points")).ClickAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { Name = $"Run {game}", Exact = true }).CheckAsync();
        await Assertions.Expect(Card(page, game)).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Close Games by points" }).ClickAsync();
    }

    /// <summary>Seat someone through "Seat at…": no table focused, their name opens the list of tables, one is picked.</summary>
    public static async Task SeatAtAsync(IPage page, string person, string game)
    {
        await page.Keyboard.PressAsync("Escape");
        var trayToggle = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not seated \\(") });
        if (await trayToggle.IsVisibleAsync() && await trayToggle.GetAttributeAsync("aria-expanded") == "false")
        {
            await trayToggle.ClickAsync();
        }

        await page.GetByRole(AriaRole.Button, new() { Name = $"Seat {person} at…", Exact = true }).ClickAsync();
        var list = page.GetByRole(AriaRole.Dialog, new() { Name = $"Seat {person} at…" });
        await list.GetByRole(AriaRole.Button).Filter(new() { HasTextRegex = new Regex($"^\\d+\\. {Regex.Escape(game)}") }).ClickAsync();
        await Assertions.Expect(list).ToHaveCountAsync(0);
        await Assertions.Expect(Players(Card(page, game))).ToContainTextAsync(person);
    }

    /// <summary>Publish through the header's one Publish and its confirm step.</summary>
    public static async Task PublishAsync(IPage page)
    {
        await Publish(page).ClickAsync();
        var confirm = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Publish tonight's tables" });
        await confirm.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Publish( anyway)?$") }).ClickAsync();
        await Assertions.Expect(page.Locator(".bw-banner.ok")).ToContainTextAsync("Published.");
    }

    /// <summary>Screenshots for the design check, when BT_SHOTS names a folder.</summary>
    public static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("BT_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name), FullPage = false });
        }
    }
}
