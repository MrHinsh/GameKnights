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
    /// <summary>On My picks: picks save as you go; wait for the last save, then "← Back to …" returns to the Night page.</summary>
    public static async Task SavedAndBackAsync(IPage page)
    {
        await Assertions.Expect(page.Locator(".sr-status")).ToHaveTextAsync("Saved");
        await BackAsync(page);
    }

    /// <summary>On My picks: "← Back to …", back on the Night page.</summary>
    public static async Task BackAsync(IPage page)
    {
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex("^← Back to ") }).ClickAsync();
        await Assertions.Expect(page).ToHaveURLAsync(new Regex("/nights/[0-9a-f-]+(\\?|$)"));
    }

    /// <summary>
    /// On the night page, as a browser with no name: "I'm coming", then join as a new person with this name. As
    /// JoinName.dc.html draws it, the sheet closes on this night's Night page, with "You're coming ✓".
    /// </summary>
    public static async Task AddNameAsync(IPage page, string name)
    {
        await page.Locator(".np-hero").GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
        await NewAsync(sheet, name);
        await Assertions.Expect(sheet).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator(".np-hero .np-coming")).ToBeVisibleAsync();
    }

    /// <summary>On the night page, as a browser with no name: join as a new person, then "Pick your games →" opens My picks.</summary>
    public static async Task AddNameAndPickAsync(IPage page, string name)
    {
        await AddNameAsync(page, name);
        await page.Locator(".np-hero").GetByRole(AriaRole.Link, new() { Name = "Pick your games →" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/picks/"));
    }

    /// <summary>
    /// On Nights, as a browser with no name: "I'm coming" on an open night's card opens the Join name sheet (board 17c),
    /// the only place Nights asks for a name.
    /// </summary>
    public static async Task<ILocator> NightsSheetAsync(IPage page)
    {
        await page.Locator(".nl-im-coming").First.ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Join name" });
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

    /// <summary>On the Night page a phone opens on Who's coming; this makes sure it shows (on desktop it always does).</summary>
    public static async Task ShowPeopleAsync(IPage page)
    {
        if (page.ViewportSize is not { Width: < 768 })
        {
            return;
        }

        await page.Locator(".np-seg button").Filter(new() { HasTextRegex = new Regex("^Who's coming") }).ClickAsync();
        await Assertions.Expect(page.Locator(".np-who")).ToBeVisibleAsync();
    }
    /// <summary>On the Night page on a phone, "Games offered (n)" shows the games; on desktop they always show.</summary>
    public static async Task ShowGamesAsync(IPage page)
    {
        // My picks has no switch: Games offered always shows.
        if (page.ViewportSize is not { Width: < 768 } || !page.Url.Contains("/nights/") || page.Url.Contains("/picks/"))
        {
            return;
        }

        await page.Locator(".np-seg button").Filter(new() { HasTextRegex = new Regex("^Games offered") }).ClickAsync();
        await Assertions.Expect(page.Locator(".np-games")).ToBeVisibleAsync();
    }

    /// <summary>
    /// The Night page's filters for one group: on a phone the Filters sheet (opened here, on the Games offered tab);
    /// on desktop the group's chip opens its dialog. Returns the dialog; its choices are buttons on a phone and
    /// checkboxes on desktop, and <see cref="DoneAsync"/> applies them.
    /// </summary>
    public static async Task<ILocator> FiltersAsync(IPage page, string group)
    {
        await ShowGamesAsync(page);
        if (page.ViewportSize is { Width: < 768 })
        {
            await page.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Filters") }).ClickAsync();
            return page.GetByRole(AriaRole.Dialog, new() { Name = "Filters" });
        }

        await page.GetByRole(AriaRole.Button, new() { Name = $"{group} ▾" }).ClickAsync();
        return page.GetByRole(AriaRole.Dialog, new() { Name = group });
    }

    /// <summary>Chooses one choice in a dialog from <see cref="FiltersAsync"/>.</summary>
    public static Task ChooseAsync(ILocator dialog, string choice) =>
        dialog.GetByRole(AriaRole.Button, new() { Name = choice, Exact = true }).Or(dialog.GetByRole(AriaRole.Checkbox, new() { Name = choice, Exact = true })).ClickAsync();

    /// <summary>Applies the choices: "Show n games" in the sheet, Close in a chip's dialog.</summary>
    public static Task DoneAsync(ILocator dialog) =>
        dialog.GetByRole(AriaRole.Button, new() { NameRegex = new Regex(@"^(Show \d+ games?|Close)$") }).ClickAsync();

    [GeneratedRegex("^I'm new: join as")]
    private static partial Regex ImNew();
}
