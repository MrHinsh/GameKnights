using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static GameKnights.Tests.E2E.BuildTablesPage;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables v3 (T280; T254 kept): the first auto build makes the tables; with tables, a method builds a preview
/// shown on the cards, which "Use this" takes and "Undo" drops; a move by hand is undone and redone with the keys; Checks
/// lists problems with their fix; History lists the night's builds and restores one, which is a new entry; the one Publish
/// counts the problems and confirms first, and after publishing a restore only marks changes to publish. The date in the
/// header switches between the open nights, on a desktop and a phone.
/// </summary>
public class BuildTablesMethodsTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_organiser_builds_previews_uses_undoes_restores_from_History_and_publishes()
    {
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        await page.SetViewportSizeAsync(1280, 900);
        var methods = page.GetByRole(AriaRole.Radiogroup, new() { Name = "Table building method" });
        await Assertions.Expect(methods.GetByRole(AriaRole.Radio)).ToHaveTextAsync(["By hand", "Points (Borda)", "Runoff (STV)"]);

        // No tables yet: Points (Borda) builds them at once.
        await methods.GetByRole(AriaRole.Radio, new() { Name = "Points (Borda)" }).ClickAsync();
        await Assertions.Expect(Cards(page).First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-method-line]")).ToHaveTextAsync("On the board: Points (Borda)");
        var tables = await Cards(page).CountAsync();

        // A move by hand is counted, and undone and redone with the keys.
        var chip = page.Locator("section.bw-card li.bw-chip").GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Seat .+ at…$") }).First;
        var who = Regex.Match((await chip.GetAttributeAsync("aria-label"))!, "^Seat (.+) at…$").Groups[1].Value;
        await chip.ClickAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = $"Seat {who} at…" }).GetByRole(AriaRole.Button, new() { Name = "Not seated" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-method-line]")).ToHaveTextAsync("On the board: Points (Borda) + 1 change by hand");
        await Assertions.Expect(NotSeated(page)).ToContainTextAsync(who);
        await page.Keyboard.PressAsync("Control+z");
        await Assertions.Expect(page.Locator("[data-method-line]")).ToHaveTextAsync("On the board: Points (Borda)");
        await page.Keyboard.PressAsync("Control+Shift+z");
        await Assertions.Expect(page.Locator("[data-method-line]")).ToHaveTextAsync("On the board: Points (Borda) + 1 change by hand");

        // Checks: the unseated person is a problem with its fix, and Publish counts it.
        await (await ToolAsync(page, "⚠ Checks")).ClickAsync();
        var checks = page.GetByRole(AriaRole.List, new() { Name = "Problems and suggestions" });
        await Assertions.Expect(checks).ToContainTextAsync("not seated");
        await checks.GetByRole(AriaRole.Button, new() { Name = $"Seat {who} at…" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = $"Seat {who} at…" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Dialog, new() { Name = $"Seat {who} at…" }).GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Assertions.Expect(Publish(page)).ToHaveTextAsync(new Regex("^Publish \\(\\d+ problems?\\)$"));

        // With tables, picking By hand builds a preview on the cards: Use this asks before replacing the change by hand.
        await methods.GetByRole(AriaRole.Radio, new() { Name = "By hand" }).ClickAsync();
        var preview = page.GetByRole(AriaRole.Region, new() { Name = "Preview of By hand" });
        await Assertions.Expect(preview).ToContainTextAsync("Check the tables below, then use them or undo.");
        await Assertions.Expect(page.Locator("section.bw-card.preview")).ToHaveCountAsync(tables);
        await preview.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Assertions.Expect(preview).ToHaveCountAsync(0);
        await Assertions.Expect(Cards(page)).ToHaveCountAsync(tables);
        await methods.GetByRole(AriaRole.Radio, new() { Name = "Points (Borda)" }).ClickAsync();
        await preview.Page.GetByRole(AriaRole.Region, new() { Name = "Preview of Points (Borda)" }).GetByRole(AriaRole.Button, new() { Name = "Use this" }).ClickAsync();
        var replace = page.GetByRole(AriaRole.Alertdialog, new() { Name = "Replace the tables" });
        await Assertions.Expect(replace).ToContainTextAsync("1 change by hand will be lost");
        await replace.GetByRole(AriaRole.Button, new() { Name = "Replace" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-method-line]")).ToHaveTextAsync("On the board: Points (Borda)");

        // History: the builds are there, newest first (undo and redo take a kept draft again, so they are builds too).
        var history = page.GetByRole(AriaRole.List, new() { Name = "History" });
        await Assertions.Expect(history.GetByRole(AriaRole.Listitem).First).ToContainTextAsync("Points (Borda)");
        var entries = await history.GetByRole(AriaRole.Listitem).CountAsync();
        Assert.True(entries >= 2, $"History has {entries} entries.");

        // Clear all asks first; History restores what was there, as a new entry.
        await (await ToolAsync(page, "Clear all", exact: true)).ClickAsync();
        await page.GetByRole(AriaRole.Alertdialog, new() { Name = "Clear all tables" }).GetByRole(AriaRole.Button, new() { Name = "Clear all" }).ClickAsync();
        await Assertions.Expect(Cards(page)).ToHaveCountAsync(0);
        await Assertions.Expect(history.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(entries + 1);
        await history.GetByRole(AriaRole.Listitem).Nth(1).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Restore the Points \\(Borda\\) build") }).ClickAsync();
        await Assertions.Expect(Cards(page)).ToHaveCountAsync(tables);
        await Assertions.Expect(history.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(entries + 2);
        await Assertions.Expect(history.GetByRole(AriaRole.Listitem).First).ToContainTextAsync("Restored");
        await Shot(page, "desktop-1280-history.png");

        // One Publish, with a confirm step that lists the problems.
        await PublishAsync(page);
        await Assertions.Expect(page.Locator("[data-stat=state]")).ToHaveTextAsync("Published · no changes since");
        await Assertions.Expect(Publish(page)).ToBeDisabledAsync();
        await Assertions.Expect(page.Locator("#publish-why")).ToHaveTextAsync("Nothing to publish: no changes since it was published.");

        // Restoring after publishing (here the cleared board) only marks changes to publish; members keep the published tables.
        await history.GetByRole(AriaRole.Listitem).Nth(1).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Restore the By hand build") }).ClickAsync();
        await Assertions.Expect(history.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(entries + 3);
        await Assertions.Expect(Cards(page)).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator("[data-stat=state]")).ToHaveTextAsync("Published · changes not published");
    }

    [Fact]
    public async Task The_page_opens_on_the_next_night_and_the_date_switches_to_another_open_night_on_a_desktop_and_a_phone()
    {
        DateOnly later;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var alex = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
            var current = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!;
            later = current.Date.AddDays(17);
            var made = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(later, new TimeOnly(19, 0), new TimeOnly(23, 0), "Switcher night", null, null), alex, Ct);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
        }

        foreach (var (w, h) in new[] { (1280, 900), (375, 812) })
        {
            var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
            await page.SetViewportSizeAsync(w, h);
            var switcher = page.GetByRole(AriaRole.Combobox, new() { Name = "Switch night" });
            var first = await switcher.Locator("option").First.TextContentAsync();
            await Assertions.Expect(switcher.Locator("option:checked")).ToHaveTextAsync(first!);

            await switcher.SelectOptionAsync(new SelectOptionValue { Label = later.ToString("dddd d MMMM") });
            // The switcher changes the address in the page (no full load), so poll the address rather than wait for a load event.
            await Assertions.Expect(page).ToHaveURLAsync(new Regex("/organiser/build-tables\\?night=[0-9a-f-]+$"));
            await Assertions.Expect(switcher.Locator("option:checked")).ToHaveTextAsync(later.ToString("dddd d MMMM"));
            await Assertions.Expect(page.Locator("[data-empty]")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("[data-stat=tables]")).ToContainTextAsync("0 tables");
        }
    }
}
