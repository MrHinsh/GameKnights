using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static GameKnights.Tests.E2E.BuildTablesPage;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables v3 (T280; boards 16 v3 and 16b v3): one workspace. On a desktop the header counts seated, tables and first
/// choices; the table cards are three across; a card's actions are Focus, Who wants this, Swap game, Teaching and Remove
/// table; people move with "Seat at…" or by dragging; a focused table seats from Not seated with one click. On a phone the
/// cards are one column, the tools are a bottom sheet that opens and closes, Not seated is a bar that expands, and tapping
/// a card shows its actions; every target is at least 44px.
/// </summary>
public class BuildTablesBoardTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task On_a_desktop_the_cards_are_three_across_and_people_move_with_Seat_at_drag_and_the_card_actions()
    {
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(1280, 900);
        await Assertions.Expect(page.Locator("[data-stat=state]")).ToHaveTextAsync("Draft · not published");

        await RunAsync(page, "CATAN");
        await RunAsync(page, "Pandemic");
        await RunAsync(page, "Azul");
        var catan = Card(page, "CATAN");
        await Assertions.Expect(catan).ToContainTextAsync("Casey Host");
        await Assertions.Expect(page.Locator("[data-stat=tables]")).ToContainTextAsync("3 tables");

        // Three across: the three cards share a row.
        var tops = new List<double>();
        foreach (var game in new[] { "CATAN", "Pandemic", "Azul" })
        {
            tops.Add((await Card(page, game).BoundingBoxAsync())!.Y);
        }

        Assert.True(tops.Max() - tops.Min() < 2, $"The cards are not in one row: {string.Join(", ", tops)}");
        await Shot(page, "desktop-1280.png");

        // Seat at…: Dana from Not seated to CATAN, with her rank on her chip.
        await SeatAtAsync(page, "Dana Player", "CATAN");
        await Assertions.Expect(Players(catan).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Dana Player" })).ToContainTextAsync("1st");
        await Assertions.Expect(page.Locator("[data-stat=seated]")).ToContainTextAsync(new Regex("^\\d+ of \\d+ seated$"));

        // Drag: Harper onto CATAN.
        await NotSeated(page).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Harper" }).DragToAsync(catan);
        await Assertions.Expect(Players(catan)).ToContainTextAsync("Harper");

        // A focused table seats from Not seated with one click; the filter shows only its voters.
        var pandemic = Card(page, "Pandemic");
        await pandemic.HoverAsync();
        await pandemic.GetByRole(AriaRole.Button, new() { Name = "Focus Pandemic" }).ClickAsync();
        await Assertions.Expect(pandemic.GetByRole(AriaRole.Button, new() { Name = "Focus Pandemic" })).ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByRole(AriaRole.Checkbox, new() { NameRegex = new Regex("^Only those who picked Table \\d+, Pandemic\\. Tap a name to seat them there\\.$") }).CheckAsync();
        await Assertions.Expect(NotSeated(page)).ToContainTextAsync("Ellis Player");
        await Assertions.Expect(NotSeated(page)).Not.ToContainTextAsync("Gus");
        await NotSeated(page).GetByRole(AriaRole.Button, new() { Name = "Seat Ellis Player at Pandemic", Exact = true }).ClickAsync();
        await Assertions.Expect(Players(pandemic)).ToContainTextAsync("Ellis Player");

        // Who wants this: everyone who voted for it, with where they sit; one click seats them here.
        await pandemic.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Who wants Pandemic") }).ClickAsync();
        var wants = page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Who wants Pandemic") });
        await Assertions.Expect(wants.GetByRole(AriaRole.Button, new() { Name = "Seat Ellis Player at Pandemic" })).ToContainTextAsync("here");
        await wants.GetByRole(AriaRole.Button, new() { Name = "Seat Frankie at Pandemic" }).ClickAsync();
        await Assertions.Expect(Players(pandemic)).ToContainTextAsync("Frankie");

        // Teaching: table teach on for Pandemic, then a tutorial link; the card says so.
        await pandemic.GetByRole(AriaRole.Button, new() { Name = "Teaching…" }).ClickAsync();
        var teach = page.GetByRole(AriaRole.Dialog, new() { Name = "Teaching for Pandemic" });
        await teach.GetByRole(AriaRole.Menuitemradio, new() { Name = "Table teach on" }).ClickAsync();
        await Assertions.Expect(pandemic).ToContainTextAsync("Table teach on");
        await pandemic.GetByRole(AriaRole.Button, new() { Name = "Teaching…" }).ClickAsync();
        await teach.GetByLabel("Tutorial link").FillAsync("https://example.com/how-to-play");
        await teach.GetByRole(AriaRole.Button, new() { Name = "Save link" }).ClickAsync();
        await Assertions.Expect(pandemic).ToContainTextAsync("tutorial link");

        // Swap game: Casey's other games, or why there are none.
        await catan.HoverAsync();
        await catan.GetByRole(AriaRole.Button, new() { Name = "Swap game…" }).ClickAsync();
        var swap = page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Swap to another of") });
        await Assertions.Expect(swap).ToBeVisibleAsync();
        await swap.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        // Remove table asks first; its people go back to Not seated.
        var azul = Card(page, "Azul");
        await azul.HoverAsync();
        await azul.GetByRole(AriaRole.Button, new() { Name = "Remove table" }).ClickAsync();
        var remove = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Remove the table" });
        await Assertions.Expect(remove).ToContainTextAsync("Remove Azul?");
        await remove.GetByRole(AriaRole.Button, new() { Name = "Remove table" }).ClickAsync();
        await Assertions.Expect(Card(page, "Azul")).ToHaveCountAsync(0);

        // Keys: 1 focuses the first table (whichever it is: the phone test may have left tables in another order), Esc
        // clears it.
        var first = Cards(page).First;
        await Assertions.Expect(first.Locator(".bw-no")).ToHaveTextAsync("1");
        await page.Keyboard.PressAsync("1");
        await Assertions.Expect(first).ToHaveClassAsync(new Regex("\\bfocus\\b"));
        await Assertions.Expect(page.Locator("section.bw-card.focus")).ToHaveCountAsync(1);
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(page.Locator("section.bw-card.focus")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task On_a_phone_the_cards_are_one_column_the_tools_are_a_sheet_and_Not_seated_expands()
    {
        await MakeTablesAsync();
        var phone = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await phone.SetViewportSizeAsync(375, 812);
        await Assertions.Expect(Cards(phone)).ToHaveCountAsync(2);

        // One column.
        var a = (await Cards(phone).Nth(0).BoundingBoxAsync())!;
        var b = (await Cards(phone).Nth(1).BoundingBoxAsync())!;
        Assert.True(b.Y >= a.Y + a.Height - 1, "The phone cards are not one column.");
        Assert.True(Math.Abs(a.X - b.X) < 2, "The phone cards are not one column.");

        // The Tools sheet: the button toggles it, tapping outside closes it, picking a tool closes it.
        var tools = ToolsButton(phone);
        var sheet = phone.GetByRole(AriaRole.Dialog, new() { Name = "Tools" });
        await Assertions.Expect(tools).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(phone.Locator("#toolrow")).ToBeHiddenAsync();
        await tools.ClickAsync();
        await Assertions.Expect(sheet).ToBeVisibleAsync();
        await Shot(phone, "phone-375-tools.png");
        await tools.ClickAsync(new() { Force = true });
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await tools.ClickAsync();
        await Assertions.Expect(phone.Locator("[data-scrim]")).ToBeVisibleAsync();
        await phone.Mouse.ClickAsync(20, 250);
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await tools.ClickAsync();
        await sheet.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^⚠ Checks") }).ClickAsync();
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await Assertions.Expect(phone.GetByRole(AriaRole.List, new() { Name = "Problems and suggestions" })).ToBeVisibleAsync();
        await phone.Keyboard.PressAsync("Escape");
        await Assertions.Expect(phone.GetByRole(AriaRole.List, new() { Name = "Problems and suggestions" })).ToHaveCountAsync(0);

        // Not seated is a bar that expands.
        var bar = phone.GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Not seated \\(") });
        await Assertions.Expect(bar).ToHaveAttributeAsync("aria-expanded", "false");
        await Assertions.Expect(NotSeated(phone)).ToBeHiddenAsync();
        await bar.ClickAsync();
        await Assertions.Expect(NotSeated(phone)).ToBeVisibleAsync();
        await bar.ClickAsync();
        await Assertions.Expect(NotSeated(phone)).ToBeHiddenAsync();

        // Tapping a card shows its actions.
        var catan = Card(phone, "CATAN");
        var focus = catan.GetByRole(AriaRole.Button, new() { Name = "Focus CATAN" });
        await Assertions.Expect(focus).ToBeHiddenAsync();
        await catan.Locator(".bw-meta").ClickAsync();
        await Assertions.Expect(focus).ToBeVisibleAsync();
        await Shot(phone, "phone-375.png");

        // Seat at… on a phone.
        await SeatAtAsync(phone, "Gus", "CATAN");

        // Every target is at least 44px tall.
        await catan.Locator(".bw-meta").ClickAsync();
        foreach (var target in new[] { tools, bar, Publish(phone), focus, catan.GetByRole(AriaRole.Button, new() { Name = "Seat Gus at…" }), phone.GetByRole(AriaRole.Combobox, new() { Name = "Switch night" }) })
        {
            var box = await target.BoundingBoxAsync();
            Assert.True(box!.Height >= 43.5, $"A target is {box.Height}px tall.");
        }
    }

    /// <summary>CATAN and Pandemic run, through the use cases, for the phone test.</summary>
    private async Task MakeTablesAsync()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var alex = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var offers = (await arrange.GetVotersAsync(night, alex, Ct)).Value!.Offers;
        var games = sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>();
        var names = await games.GetManyAsync(offers.Select(o => o.GameId).ToList(), Ct);
        var run = offers.Where(o => names[o.GameId].Name is "CATAN" or "Pandemic").Select(o => o.OfferId).ToList();
        Assert.True((await arrange.SetGamesThatRunAsync(night, run, alex, Ct)).IsSuccess);
    }
}
