using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables, revised B (boards 16 and 16b; spec US2 scenario 4): the tables are visible without scrolling; the
/// not-seated tray shows only voters for the focused table's game until the filter is switched off; "Who wants this"
/// groups voters by place with one-tap Seat; "Seat all 1st choices" stops at the table's most players; on a phone the
/// games picker folds, the tables are tabs with ‹ ›, and the tray opens and closes as a bottom sheet.
/// </summary>
public class BuildTablesBoardTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_board_filters_groups_seats_and_works_on_a_phone()
    {
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(1280, 900);

        // Tick CATAN: its table appears and is focused; the tables pane is on screen without scrolling.
        await page.GetByRole(AriaRole.Button, new() { Name = "Run CATAN", Exact = true }).ClickAsync();
        var catan = Card(page, "CATAN");
        await Assertions.Expect(catan).ToContainTextAsync("Casey Host");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Tables") })).ToBeInViewportAsync();
        await Assertions.Expect(catan).ToBeInViewportAsync();
        await Shot(page, "desktop-1280.png");

        // At most two players at CATAN: Seat all 1st choices seats one of Dana and Harper (sign-up order) and stops.
        await SetMostPlayersAsync(1, 2);
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await catan.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("Who wants this \\(3\\)") }).ClickAsync();
        await Assertions.Expect(catan).ToContainTextAsync("1st (2)");
        await Assertions.Expect(catan).ToContainTextAsync("2nd (1)");
        await catan.GetByRole(AriaRole.Button, new() { Name = "Seat all 1st choices (2)" }).ClickAsync();
        await Assertions.Expect(catan.GetByRole(AriaRole.Button, new() { Name = "Table is full" })).ToBeDisabledAsync();
        await Assertions.Expect(catan.GetByRole(AriaRole.List)).ToContainTextAsync("Dana Player");
        await Assertions.Expect(catan.GetByRole(AriaRole.List)).Not.ToContainTextAsync("Harper");
        await Assertions.Expect(catan).ToContainTextAsync("2 seated · min 2 · max 2");

        // Tick Pandemic: it is focused, and the tray shows only who voted for it, best place first.
        await page.GetByRole(AriaRole.Button, new() { Name = "Run Pandemic", Exact = true }).ClickAsync();
        var pandemic = Card(page, "Pandemic");
        await Assertions.Expect(pandemic.GetByRole(AriaRole.Button, new() { Name = "Focus Pandemic" })).ToHaveAttributeAsync("aria-pressed", "true");
        var filter = page.GetByRole(AriaRole.Button, new() { Name = "Voted for the focused game" });
        await Assertions.Expect(filter).ToHaveAttributeAsync("aria-pressed", "true");
        var tray = page.GetByRole(AriaRole.List, new() { Name = "Not seated yet" });
        await Assertions.Expect(tray).ToContainTextAsync("Ellis Player");
        await Assertions.Expect(tray).ToContainTextAsync("Frankie");
        await Assertions.Expect(tray).Not.ToContainTextAsync("Gus");
        await Assertions.Expect(tray).Not.ToContainTextAsync("Harper");

        // Switched off, everyone unseated shows.
        await filter.ClickAsync();
        await Assertions.Expect(filter).ToHaveAttributeAsync("aria-pressed", "false");
        await Assertions.Expect(tray).ToContainTextAsync("Gus");
        await Assertions.Expect(tray).ToContainTextAsync("Harper");
        await filter.ClickAsync();

        // Who wants this: grouped by place, one tap seats.
        await pandemic.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("Who wants this") }).ClickAsync();
        await Assertions.Expect(pandemic).ToContainTextAsync("1st (2)");
        await pandemic.GetByRole(AriaRole.Button, new() { Name = "Seat Ellis Player at Pandemic", Exact = true }).ClickAsync();
        await Assertions.Expect(pandemic.GetByRole(AriaRole.List)).ToContainTextAsync("Ellis Player");
        await Assertions.Expect(pandemic).ToContainTextAsync("1st (1)");

        // The tray seats at the focused table.
        await tray.GetByRole(AriaRole.Button, new() { Name = "Seat Frankie at Pandemic", Exact = true }).ClickAsync();
        await Assertions.Expect(pandemic.GetByRole(AriaRole.List)).ToContainTextAsync("Frankie");

        // A phone: the games picker folds, tables are tabs with ‹ ›, the tray is a bottom sheet.
        var phone = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await phone.SetViewportSizeAsync(375, 812);
        var games = phone.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Games by points") });
        await Assertions.Expect(games).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(phone.GetByRole(AriaRole.Button, new() { Name = "Run CATAN", Exact = true })).ToBeHiddenAsync();
        await Assertions.Expect(phone.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Tables") })).ToBeInViewportAsync();
        var tabs = phone.GetByRole(AriaRole.Tab);
        await Assertions.Expect(tabs).ToHaveTextAsync(["CATAN", "Pandemic"]);
        await Assertions.Expect(Card(phone, "CATAN")).ToBeVisibleAsync();
        await Assertions.Expect(Card(phone, "Pandemic")).ToBeHiddenAsync();
        await Assertions.Expect(Card(phone, "CATAN")).ToBeInViewportAsync();
        await Shot(phone, "phone-375.png");
        await phone.GetByRole(AriaRole.Button, new() { Name = "Next table" }).ClickAsync();
        await Assertions.Expect(Card(phone, "Pandemic")).ToBeVisibleAsync();
        await Assertions.Expect(Card(phone, "CATAN")).ToBeHiddenAsync();
        await Assertions.Expect(phone.GetByRole(AriaRole.Tab, new() { Name = "Pandemic" })).ToHaveAttributeAsync("aria-selected", "true");
        await phone.GetByRole(AriaRole.Tab, new() { Name = "CATAN" }).ClickAsync();
        await Assertions.Expect(Card(phone, "CATAN")).ToBeVisibleAsync();

        await games.ClickAsync();
        await Assertions.Expect(phone.GetByRole(AriaRole.Button, new() { Name = "Run CATAN", Exact = true })).ToBeVisibleAsync();
        await Shot(phone, "phone-375-games-open.png");

        // The whole chip is one control: tapping its name ticks the game and adds its table.
        var splendor = phone.GetByRole(AriaRole.Button, new() { Name = "Run Azul", Exact = true });
        await Assertions.Expect(splendor).ToHaveAttributeAsync("aria-pressed", "false");
        Assert.True((await splendor.BoundingBoxAsync())!.Height >= 44, "The game chip is under 44px tall.");
        await splendor.GetByText("Azul", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(splendor).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(phone.GetByRole(AriaRole.Tab, new() { Name = "Azul" })).ToBeVisibleAsync();

        var sheet = phone.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not seated yet") });
        await Assertions.Expect(sheet).ToHaveAttributeAsync("aria-expanded", "true");
        var phoneTray = phone.GetByRole(AriaRole.List, new() { Name = "Not seated yet" });
        await Assertions.Expect(phoneTray).ToBeVisibleAsync();
        await sheet.ClickAsync();
        await Assertions.Expect(sheet).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(phoneTray).ToBeHiddenAsync();
        await sheet.ClickAsync();
        await Assertions.Expect(phoneTray).ToBeVisibleAsync();

        // Every target on the phone is at least 44px tall.
        foreach (var name in new[] { "Next table", "Previous table", "Voted for the focused game" })
        {
            var box = await phone.GetByRole(AriaRole.Button, new() { Name = name }).BoundingBoxAsync();
            Assert.True(box!.Height >= 44, $"{name} is {box.Height}px tall.");
        }
    }

    private static ILocator Card(IPage page, string game) =>
        page.Locator("section.table").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex($": {Regex.Escape(game)}$"), IncludeHidden = true }) });

    private async Task SetMostPlayersAsync(int tableNo, int most)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var alex = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var draft = (await arrange.GetDraftAsync(night, alex, Ct)).Value!;
        var table = draft.Draft.Single(t => t.TableNo == tableNo);
        Assert.True((await arrange.OverrideTableAsync(night, tableNo, table.Host, Math.Min(table.MinPlayers, most), most, alex, Ct)).IsSuccess);
    }

    /// <summary>Screenshots for the design check, when BT_SHOTS names a folder.</summary>
    private static async Task Shot(IPage page, string name)
    {
        if (Environment.GetEnvironmentVariable("BT_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name) });
        }
    }
}
