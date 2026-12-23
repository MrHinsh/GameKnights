using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-031, FR-309-1 (AuditTrail.dc.html): an organiser adds a name-only member, then finds that change on the audit
/// trail by searching and by its kind chip, with who did it and how; a search with nothing in it says Nothing matches.
/// On a phone the entries are compact rows that open in place; on desktop a table. Members are refused.
/// </summary>
[Collection(AppCollection.Name)]
public class AuditJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_searches_the_audit_trail_and_filters_it_by_kind()
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/members");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await page.GetByLabel("Add a name-only member").FillAsync("Quinn Audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Name-only members" })).ToContainTextAsync("Quinn Audit");

        var trail = page.GetByRole(AriaRole.Table, new() { Name = "Audit trail" });
        // Kinds read as words, never code names (hand test of 445c13e).
        var row = trail.GetByRole(AriaRole.Row).Filter(new() { HasText = "Name only member added" });
        // The audit trail is written as the change's event is delivered, so look again until it is there.
        for (var i = 0; i < 20; i++)
        {
            await page.GotoAsync(app.BaseUrl + "/organiser/audit");
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await page.GetByLabel("Search people and changes").FillAsync("Quinn Audit");
            await page.WaitForTimeoutAsync(800);
            if (await row.CountAsync() > 0)
            {
                break;
            }
        }

        await Assertions.Expect(page.GetByText("Help · Audit trail")).ToBeVisibleAsync();
        await Assertions.Expect(row).ToHaveCountAsync(1);
        await Assertions.Expect(row).ToContainTextAsync("Alex Organiser");
        await Assertions.Expect(row).ToContainTextAsync("Website");
        await Assertions.Expect(row).ToContainTextAsync("Quinn Audit");
        await Assertions.Expect(trail).Not.ToContainTextAsync("NameOnlyMemberAdded");
        Assert.DoesNotMatch(new Regex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}"), await trail.InnerTextAsync());
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Showing" })).ToContainTextAsync("Showing 1 of 1");

        // The kind chip keeps only that kind.
        await page.GetByLabel("Search people and changes").FillAsync("");
        await page.GetByRole(AriaRole.Group, new() { Name = "Kind" }).GetByRole(AriaRole.Button, new() { Name = "Name only member added" }).ClickAsync();
        await Assertions.Expect(trail.GetByRole(AriaRole.Row).Nth(1)).ToContainTextAsync("Name only member added");
        Assert.Equal(await trail.GetByRole(AriaRole.Row).CountAsync() - 1, await trail.GetByRole(AriaRole.Row).Filter(new() { HasText = "Name only member added" }).CountAsync());

        // FR-031's Person and From/To filters: the person keeps the change; nothing is recorded in the future.
        await page.GetByLabel("Person").FillAsync("Quinn Audit");
        await page.GetByLabel("Person").DispatchEventAsync("change");
        await Assertions.Expect(row).ToHaveCountAsync(1);
        await page.GetByLabel("From").FillAsync("2099-01-01");
        await page.GetByLabel("From").DispatchEventAsync("change");
        await Assertions.Expect(row).ToHaveCountAsync(0);
        await page.GetByLabel("From").FillAsync("");
        await page.GetByLabel("From").DispatchEventAsync("change");
        await Assertions.Expect(row).ToHaveCountAsync(1);
        await Assertions.Expect(page.GetByLabel("Night")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByLabel("To", new() { Exact = true })).ToBeVisibleAsync();
        await page.GetByLabel("Person").FillAsync("");
        await page.GetByLabel("Person").DispatchEventAsync("change");

        // A search that finds nothing says so and offers to clear.
        await page.GetByLabel("Search people and changes").FillAsync("zzzz nothing zzzz");
        await Assertions.Expect(page.GetByText("Nothing matches.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Clear filters" }).ClickAsync();
        await Assertions.Expect(trail).ToBeVisibleAsync();
    }

    /// <summary>AuditTrail.dc.html on a phone: the compact list, each row opening in place with Who, How, Kind and When.</summary>
    [Fact]
    public async Task On_a_phone_each_entry_is_a_row_that_opens_in_place()
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 }, IsMobile = true, HasTouch = true })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Audit trail", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Table, new() { Name = "Audit trail" })).ToBeHiddenAsync();

        var first = page.Locator(".compact-list-rows .cl-sum").First;
        await Assertions.Expect(first).ToHaveAttributeAsync("aria-expanded", "false");
        await first.ClickAsync();
        await Assertions.Expect(first).ToHaveAttributeAsync("aria-expanded", "true");
        await Assertions.Expect(page.Locator(".cl-det").First).ToContainTextAsync("How:");
        await Assertions.Expect(page.Locator(".cl-det").First).ToContainTextAsync("Kind:");
    }

    [Fact]
    public async Task A_member_cannot_see_the_audit_trail()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-refused=role]")).ToContainTextAsync("organisers only");
    }
}
