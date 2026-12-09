using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-031: an organiser adds a name-only member, then finds that change on the audit trail (in the
/// organiser menu after Members) by person and kind, with who did it and how; a date range with nothing
/// in it shows nothing. Members are refused.
/// </summary>
[Collection(AppCollection.Name)]
public class AuditJourneyTests(RunningApp app)
{
    [Fact]
    public async Task An_organiser_filters_the_audit_trail_by_person_kind_and_date()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/members");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await page.GetByLabel("Add a name-only member").FillAsync("Quinn Audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Name-only members" })).ToContainTextAsync("Quinn Audit");

        await page.GetByRole(AriaRole.Navigation, new() { Name = "Organiser" }).GetByRole(AriaRole.Link, new() { Name = "Audit trail" }).ClickAsync();
        await page.WaitForURLAsync(new Regex("/organiser/audit$"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToContainTextAsync("Every change is recorded here");

        // The audit trail is written as the change's event is delivered, so look again until it is there.
        var trail = page.GetByRole(AriaRole.Table, new() { Name = "Audit trail" });
        var row = trail.GetByRole(AriaRole.Row).Filter(new() { HasText = "NameOnlyMemberAdded" });
        for (var i = 0; i < 20; i++)
        {
            await page.GetByLabel("Person").SelectOptionAsync(new SelectOptionValue { Label = "Quinn Audit" });
            if (await page.GetByLabel("Kind").Locator("option", new() { HasText = "NameOnlyMemberAdded" }).CountAsync() > 0)
            {
                await page.GetByLabel("Kind").SelectOptionAsync("NameOnlyMemberAdded");
            }

            await page.GetByRole(AriaRole.Button, new() { Name = "Show" }).ClickAsync();
            await page.WaitForTimeoutAsync(250);
            if (await row.CountAsync() > 0)
            {
                break;
            }
        }

        await Assertions.Expect(row).ToHaveCountAsync(1);
        await Assertions.Expect(row).ToContainTextAsync("Alex Organiser");
        await Assertions.Expect(row).ToContainTextAsync("Signed in");
        await Assertions.Expect(row).ToContainTextAsync("Quinn Audit");
        await Assertions.Expect(page.GetByLabel("Kind")).ToHaveValueAsync("NameOnlyMemberAdded");

        // Nothing is recorded in the future.
        await page.GetByLabel("From").FillAsync("2099-01-01");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Nothing recorded that matches.")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Clear filters" }).ClickAsync();
        await Assertions.Expect(trail).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_member_cannot_see_the_audit_trail()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/organiser/audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Only organisers");
    }
}
