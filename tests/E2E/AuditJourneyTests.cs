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

        await page.GotoAsync(app.BaseUrl + "/organiser/audit");
        await page.WaitForURLAsync(new Regex("/organiser/audit$"));
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToContainTextAsync("Every change through the club link");

        // The audit trail is written as the change's event is delivered, so look again until it is there.
        var trail = page.GetByRole(AriaRole.Table, new() { Name = "Audit trail" });
        // Kinds read as words, never code names (hand test of 445c13e); the filter keeps the kind's name as its value.
        var row = trail.GetByRole(AriaRole.Row).Filter(new() { HasText = "Name only member added" });
        for (var i = 0; i < 20; i++)
        {
            await page.GetByLabel("Person").FillAsync("Quinn Audit");
            if (await page.GetByLabel("Kind").Locator("option", new() { HasText = "Name only member added" }).CountAsync() > 0)
            {
                await page.GetByLabel("Kind").SelectOptionAsync(new SelectOptionValue { Label = "Name only member added" });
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
        await Assertions.Expect(trail).Not.ToContainTextAsync("NameOnlyMemberAdded");
        Assert.DoesNotMatch(new Regex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}"), await trail.InnerTextAsync());

        // Nothing is recorded in the future.
        await page.GetByLabel("From").FillAsync("2099-01-01");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Nothing recorded that matches.")).ToBeVisibleAsync();

        await page.GetByLabel("From").FillAsync("");
        await page.GetByRole(AriaRole.Button, new() { Name = "Show" }).ClickAsync();
        await Assertions.Expect(trail).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Navigation, new() { Name = "Pages" })).ToContainTextAsync("Page 1 of");
    }

    /// <summary>Board 24 on desktop and phone: filters card and entries table; on a phone the filters fold behind a button and entries stack. Set ORG_SHOTS to keep screenshots.</summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task The_audit_trail_matches_board_24(int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.SetViewportSizeAsync(width, height);
        await page.GotoAsync(app.BaseUrl + "/organiser/audit");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Audit trail", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#entries")).ToContainTextAsync("All nights ·");
        var toggle = page.GetByRole(AriaRole.Button, new() { Name = "Filters · All nights" });
        var show = page.GetByRole(AriaRole.Button, new() { Name = "Show" });
        if (width < 640)
        {
            await Assertions.Expect(show).ToBeHiddenAsync();
            await toggle.ClickAsync();
            await Assertions.Expect(show).ToBeVisibleAsync();
            await toggle.ClickAsync();
        }
        else
        {
            await Assertions.Expect(toggle).ToBeHiddenAsync();
            await Assertions.Expect(show).ToBeVisibleAsync();
        }

        if (Environment.GetEnvironmentVariable("ORG_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, $"audit-{width}.png"), FullPage = true });
        }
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
