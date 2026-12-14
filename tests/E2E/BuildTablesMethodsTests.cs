using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables' method panel, undo, warnings and publish sheet (T254; boards 16 and 16b): every built method is
/// listed with tonight's default marked; picking one previews it without changing the board; Use this seating asks
/// before replacing changes by hand; a move by hand is counted, undone and redone with the keys and the snackbar,
/// several steps deep; a problem focuses its fix; publishing with problems shows the sheet and is allowed; on a phone
/// the method panel is behind "Change method" and back undoes.
/// </summary>
public class BuildTablesMethodsTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    [Fact]
    public async Task An_organiser_previews_uses_adjusts_undoes_and_publishes_with_problems_on_a_desktop_and_a_phone()
    {
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(1280, 900);

        // Every built method, tonight's default marked; the method panel is on screen beside the tables.
        var methods = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Table building method" });
        await Assertions.Expect(methods).ToBeVisibleAsync();
        await Assertions.Expect(methods.Locator("label strong")).ToHaveTextAsync(["By hand", "Points (Borda)", "Runoff (STV)"]);
        await Assertions.Expect(methods.Locator("label").Filter(new() { HasText = "By hand" })).ToContainTextAsync("tonight's default");
        // T281: Runoff (STV) counts OK marks as an equal last choice, so no method is shown as not available for them.
        await Assertions.Expect(methods.Locator("[data-why]")).ToHaveCountAsync(0);
        await Assertions.Expect(methods).Not.ToContainTextAsync("Not available");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Tables") })).ToBeInViewportAsync();

        // By hand: CATAN runs and Dana is seated.
        await page.GetByRole(AriaRole.Button, new() { Name = "Run CATAN", Exact = true }).ClickAsync();
        var catan = Card(page, "CATAN");
        await SeatingJourneyTests.Seat(page, catan, "Dana Player", "CATAN");
        var status = page.Locator(".bt-status .bt-status-line");
        await Assertions.Expect(status).ToContainTextAsync(new Regex("^By hand · \\d+/\\d+ first choices"));

        // Picking Points (Borda) previews it; the board doesn't change.
        await methods.GetByRole(AriaRole.Radio).Nth(1).CheckAsync();
        var preview = page.GetByRole(AriaRole.Region, new() { Name = "Preview of Points (Borda)" });
        await Assertions.Expect(preview).ToContainTextAsync(new Regex("Points \\(Borda\\): \\d+/\\d+ first choices · now: \\d+/\\d+"));
        await Assertions.Expect(preview).ToContainTextAsync("Noted in the club log.");
        await Assertions.Expect(page.Locator("section.table")).ToHaveCountAsync(1);
        await Assertions.Expect(catan.GetByRole(AriaRole.List)).ToContainTextAsync("Dana Player");

        // Using it with a change by hand asks first; Replace takes it.
        await preview.GetByRole(AriaRole.Button, new() { Name = "Use this seating" }).ClickAsync();
        var ask = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Replace the board" });
        await Assertions.Expect(ask).ToContainTextAsync("Replace the board with Points (Borda)? Your 1 change by hand will be lost.");
        await ask.GetByRole(AriaRole.Button, new() { Name = "Replace" }).ClickAsync();
        var snack = page.Locator(".bt-snack");
        await Assertions.Expect(snack).ToContainTextAsync("Seating replaced with Points (Borda)");
        await Assertions.Expect(status).ToContainTextAsync(new Regex("^Points \\(Borda\\)"));
        var hand = page.Locator("[data-hand-changes]");
        await Assertions.Expect(hand).ToHaveTextAsync("Points (Borda) draft, 0 changes by hand");

        // A move by hand with "Move to…": counted, and someone not seated is a problem with its fix.
        var move = page.Locator("section.table li.seat").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Move .+ to…$") }).First;
        var who = Regex.Match((await move.GetAttributeAsync("aria-label"))!, "^Move (.+) to…$").Groups[1].Value;
        await move.ClickAsync();
        var moveTo = page.GetByRole(AriaRole.Dialog, new() { Name = $"Move {who} to" });
        await moveTo.GetByRole(AriaRole.Button, new() { Name = "Not seated" }).ClickAsync();
        await Assertions.Expect(hand).ToHaveTextAsync("Points (Borda) draft, 1 change by hand");
        var problems = page.GetByRole(AriaRole.List, new() { Name = "Problems" });
        await Assertions.Expect(problems).ToContainTextAsync("not seated");
        await Assertions.Expect(page.Locator("[data-count-live]")).ToContainTextAsync("problem");
        await Assertions.Expect(page.Locator(".bt-badge").First).ToHaveAttributeAsync("aria-label", new Regex("^\\d+ problems?$"));

        // Tapping the problem offers its fix; Cancel leaves the board as it is.
        await problems.GetByRole(AriaRole.Button).Filter(new() { HasText = "not seated" }).ClickAsync();
        var fix = page.GetByRole(AriaRole.Dialog, new() { NameRegex = new Regex("^Move .+ to$") });
        await Assertions.Expect(fix).ToBeVisibleAsync();
        await fix.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();

        // Publishing with problems shows the sheet: Fix first goes back, Publish anyway publishes.
        var publish = page.Locator(".bt-status").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Publish \\(\\d+ problems?\\)$") });
        await publish.ClickAsync();
        var sheet = page.GetByRole(AriaRole.Dialog, new() { Name = "Publish with problems" });
        await Assertions.Expect(sheet).ToContainTextAsync("not seated");
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Fix first" }).ClickAsync();
        await Assertions.Expect(sheet).ToHaveCountAsync(0);
        await publish.ClickAsync();
        await sheet.GetByRole(AriaRole.Button, new() { Name = "Publish anyway" }).ClickAsync();
        await Assertions.Expect(page.Locator("p.ok[role=status]")).ToContainTextAsync("Published.");

        // Undo and redo with the keys, then the snackbar, several steps deep, back to the board by hand.
        await page.Keyboard.PressAsync("Control+z");
        await Assertions.Expect(hand).ToHaveTextAsync("Points (Borda) draft, 0 changes by hand");
        await page.Keyboard.PressAsync("Control+Shift+z");
        await Assertions.Expect(hand).ToHaveTextAsync("Points (Borda) draft, 1 change by hand");
        await snack.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Assertions.Expect(hand).ToHaveTextAsync("Points (Borda) draft, 0 changes by hand");
        await snack.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Assertions.Expect(status).ToContainTextAsync(new Regex("^By hand"));
        await Assertions.Expect(hand).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("section.table")).ToHaveCountAsync(1);
        await Assertions.Expect(catan.GetByRole(AriaRole.List)).ToContainTextAsync("Dana Player");

        // Clear asks first, empties the board, and can be undone too.
        await page.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        var clear = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Clear the board" });
        await Assertions.Expect(clear).ToContainTextAsync("Clear the board?");
        await clear.GetByRole(AriaRole.Button, new() { Name = "Clear", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("section.table")).ToHaveCountAsync(0);
        await snack.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Assertions.Expect(catan.GetByRole(AriaRole.List)).ToContainTextAsync("Dana Player");

        // A phone: the method panel is behind "Change method"; back undoes the last board change.
        var phone = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await phone.SetViewportSizeAsync(375, 812);
        var change = phone.GetByRole(AriaRole.Button, new() { Name = "Change method" });
        await Assertions.Expect(change).ToHaveAttributeAsync("aria-expanded", "false");
        var phoneMethods = phone.GetByRole(AriaRole.Radiogroup, new() { Name = "Table building method" });
        await Assertions.Expect(phoneMethods).ToBeHiddenAsync();
        await change.ClickAsync();
        await Assertions.Expect(phoneMethods).ToBeVisibleAsync();
        await change.ClickAsync();

        var phoneCatan = Card(phone, "CATAN");
        var phoneMove = phoneCatan.GetByRole(AriaRole.Button, new() { Name = "Move Dana Player to…" });
        foreach (var target in new[] { change, phoneMove, phone.Locator(".bt-phone-bar button.primary") })
        {
            var box = await target.BoundingBoxAsync();
            Assert.True(box!.Height >= 44, $"A target is {box.Height}px tall.");
        }

        await phoneMove.ClickAsync();
        await phone.GetByRole(AriaRole.Dialog, new() { Name = "Move Dana Player to" }).GetByRole(AriaRole.Button, new() { Name = "Not seated" }).ClickAsync();
        await Assertions.Expect(phoneCatan.GetByRole(AriaRole.List)).Not.ToContainTextAsync("Dana Player");
        await phone.GoBackAsync();
        await Assertions.Expect(phoneCatan.GetByRole(AriaRole.List)).ToContainTextAsync("Dana Player");
        await Assertions.Expect(phone).ToHaveURLAsync(new Regex("/organiser/build-tables$"));
    }

    private static ILocator Card(IPage page, string game) =>
        page.Locator("section.table").Filter(new() { Has = page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex($": {Regex.Escape(game)}$"), IncludeHidden = true }) });
}
