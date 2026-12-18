using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// "Join the club" with one name field (board 17d, FR-314-1): on the night page "I'm coming" in the hero opens the
/// sheet; the name is typed once and "I'm new: join as …" joins a new person, or a suggested club name is picked and
/// confirmed with "That's me".
/// </summary>
internal static partial class JoinStep
{
    /// <summary>On the night page, as a browser with no name: "I'm coming", then join as a new person with this name.</summary>
    public static async Task AddNameAsync(IPage page, string name)
    {
        await page.Locator(".gn-coming").GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Join the club" });
        await NewAsync(sheet, name);
    }

    /// <summary>
    /// On Nights, as a browser with no name: "I'm coming" on an open night's card opens the Join name sheet (board 17c),
    /// the only place Nights asks for a name.
    /// </summary>
    public static async Task<ILocator> NightsSheetAsync(IPage page)
    {
        await page.Locator(".nl-im-coming").First.ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "What's your name?" });
        await Assertions.Expect(sheet).ToBeVisibleAsync();
        return sheet;
    }

    /// <summary>In any join field: type the name and choose "I'm new: join as …".</summary>
    public static async Task NewAsync(ILocator scope, string name)
    {
        await scope.GetByRole(AriaRole.Combobox, new() { Name = "Your name" }).FillAsync(name);
        await scope.GetByRole(AriaRole.Option, new() { NameRegex = ImNew() }).ClickAsync();
    }

    /// <summary>In any join field: type the start of a name, pick the suggestion and confirm it.</summary>
    public static async Task PickAsync(ILocator scope, string typed, string name)
    {
        await scope.GetByRole(AriaRole.Combobox, new() { Name = "Your name" }).FillAsync(typed);
        await scope.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^" + Regex.Escape(name) + "(\\s*last came \\d{1,2} [A-Z][a-z]{2,3})?$") }).First.ClickAsync();
        await scope.GetByRole(AriaRole.Button, new() { Name = "That's me" }).ClickAsync();
    }

    /// <summary>On the night page on a phone, "Who's coming (n)" shows the people (board 1c); on desktop they already show.</summary>
    public static async Task ShowPeopleAsync(IPage page)
    {
        if (page.ViewportSize is not { Width: < 768 })
        {
            return;
        }

        await page.Locator(".gn-switch button").Filter(new() { HasTextRegex = new Regex("^Who's coming") }).ClickAsync();
        await Assertions.Expect(page.Locator(".gn-who")).ToBeVisibleAsync();
    }
    /// <summary>On the night page on a phone, a game row's "who" opens its card (board 1c); on desktop cards already show.</summary>
    public static async Task OpenCardAsync(IPage page, string game)
    {
        var who = page.GetByRole(AriaRole.Button, new() { Name = $"Who picked {game}, and more about it" });
        if (await who.IsVisibleAsync() && await who.GetAttributeAsync("aria-expanded") != "true")
        {
            await who.ClickAsync();
        }
    }

    /// <summary>
    /// Where the night page's filters are: inline on desktop; on a phone in the "Filters" sheet (opened here), which
    /// is offered only with 8 or more games (board 1c). Null on a phone with fewer games: the search box alone.
    /// </summary>
    public static async Task<ILocator?> FiltersAsync(IPage page)
    {
        var open = page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Filters") });
        await Assertions.Expect(open.Or(page.Locator(".finder:visible")).Or(page.Locator("#gn-search")).First).ToBeVisibleAsync();
        if (await open.IsVisibleAsync())
        {
            await open.ClickAsync();
            return page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
        }

        return await page.Locator(".finder:visible").CountAsync() > 0 ? page.Locator("body") : null;
    }

    [GeneratedRegex("^I'm new: join as")]
    private static partial Regex ImNew();
}
