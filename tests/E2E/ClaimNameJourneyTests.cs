using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// FR-006a, T234 (M108, M109): a signed-in member's one-time "Are you one of these people?" step on the night
/// page. Claiming moves the name-only member's sign-ups to the account, which lands as "You"; the claim is
/// audited with the member as actor, shows on the organiser dashboard, and an organiser's Undo puts it back.
/// "None of these, I'm new" ends the step too. Accounts are never listed, and a signed-in member never sees
/// "Join the club". At 1280 and 375.
/// </summary>
[Collection(AppCollection.Name)]
public class ClaimNameJourneyTests(RunningApp app)
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_member_claims_their_name_the_organiser_sees_it_and_undoes_it(int width, int height)
    {
        var night = await NightAsync();
        var tag = width > 600 ? "Desk" : "Phone";
        var name = $"Morgan{tag.ToLowerInvariant()}";

        // Pat comes through the club link without an account and signs up for the night.
        var pat = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await pat.GotoAsync(app.BaseUrl + NightPath(night));
        await WaitUntilLive(pat);
        await pat.GetByLabel("Not on the list? Type your name").FillAsync(name);
        await pat.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
        await pat.WaitForURLAsync(new Regex("/picks/"));

        // Later Pat signs in with an account and opens the night: the step lists names, never accounts.
        var me = await SignInAsync($"pat{width}@example.com", $"Robbie{tag.ToLowerInvariant()}", width, height);
        await Assertions.Expect(me.GetByRole(AriaRole.Heading, new() { Name = "Join the club" })).Not.ToBeVisibleAsync();
        await me.GotoAsync(app.BaseUrl + NightPath(night));
        await WaitUntilLive(me);
        var step = me.GetByRole(AriaRole.Region, new() { Name = "Are you one of these people?" });
        await Assertions.Expect(step).ToBeVisibleAsync();
        await Assertions.Expect(step.GetByRole(AriaRole.Button, new() { Name = name, Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(step.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" })).ToHaveCountAsync(0);
        await Shot(me, $"claim-step-{width}.png");

        await step.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();
        await step.GetByRole(AriaRole.Button, new() { Name = "Yes, that's me" }).ClickAsync();
        await Assertions.Expect(step).ToHaveCountAsync(0);
        var who = me.GetByRole(AriaRole.Region, new() { Name = "Who's coming" });
        await Assertions.Expect(who).ToContainTextAsync(new Regex($"Robbie{tag.ToLowerInvariant()}.*You"));
        await Assertions.Expect(who).Not.ToContainTextAsync(name);

        // The step never shows again.
        await me.ReloadAsync();
        await WaitUntilLive(me);
        await Assertions.Expect(me.GetByRole(AriaRole.Heading, new() { Name = "Are you one of these people?" })).ToHaveCountAsync(0);

        // Audited with the member as actor.
        using (var scope = app.Services.CreateScope())
        {
            var audit = await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetAuditTrailAsync(50, TestContext.Current.CancellationToken);
            Assert.Contains(audit, a => a.Action == "NameClaimed" && a.Actor is not null && a.Subject == a.Actor.Value.ToString());
        }

        // The organiser sees the claim on the dashboard until dismissed, and undoes it from Members: the name is back on the night.
        var account = $"Robbie{tag.ToLowerInvariant()}";
        var organiser = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await organiser.GotoAsync(app.BaseUrl + "/organiser");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await WaitUntilLive(organiser);
        var line = organiser.GetByRole(AriaRole.Group, new() { Name = $"{account} says they're {name}" });
        await Assertions.Expect(line).ToBeVisibleAsync();
        await Shot(organiser, $"claim-dashboard-{width}.png");
        await line.GetByRole(AriaRole.Button, new() { Name = "Dismiss" }).ClickAsync();
        await Assertions.Expect(line).ToHaveCountAsync(0);

        await organiser.GotoAsync(app.BaseUrl + "/organiser/members");
        await WaitUntilLive(organiser);
        await organiser.GetByRole(AriaRole.Button, new() { Name = $"Undo merge of {name} into {account}" }).ClickAsync();
        await Shot(organiser, $"claim-undo-{width}.png");
        await organiser.GetByRole(AriaRole.Group, new() { Name = "Confirm undo merge" }).GetByRole(AriaRole.Button, new() { Name = "Yes, undo merge" }).ClickAsync();
        await Assertions.Expect(organiser.GetByText($"{name} is back as they were.")).ToBeAttachedAsync();

        // Each module puts its part back as it handles the undo: look again until the name is back.
        for (var tries = 0; tries < 20; tries++)
        {
            await me.ReloadAsync();
            await WaitUntilLive(me);
            if ((await me.GetByRole(AriaRole.Region, new() { Name = "Who's coming" }).InnerTextAsync()).Contains(name, StringComparison.Ordinal))
            {
                break;
            }

            await Task.Delay(500, TestContext.Current.CancellationToken);
        }

        await Assertions.Expect(me.GetByRole(AriaRole.Region, new() { Name = "Who's coming" })).ToContainTextAsync(name);
        await AssertNoSidewaysScroll(me);
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task None_of_these_ends_the_step_for_good(int width, int height)
    {
        var night = await NightAsync();
        var me = await SignInAsync($"newbie{width}@example.com", (width > 600 ? "Newbie Desk" : "Newbie Phone"), width, height);
        await me.GotoAsync(app.BaseUrl + NightPath(night));
        await WaitUntilLive(me);
        var step = me.GetByRole(AriaRole.Region, new() { Name = "Are you one of these people?" });
        await step.GetByRole(AriaRole.Button, new() { Name = "None of these, I'm new" }).ClickAsync();
        await Assertions.Expect(step).ToHaveCountAsync(0);

        await me.ReloadAsync();
        await WaitUntilLive(me);
        await Assertions.Expect(me.GetByRole(AriaRole.Heading, new() { Name = "Are you one of these people?" })).ToHaveCountAsync(0);

        // One answer only: a second claim is refused.
        var again = await me.APIRequest.PostAsync(app.BaseUrl + "/api/me/claim-name", new() { DataObject = new { none = true } });
        Assert.False(again.Ok);
    }

    private async Task<IPage> SignInAsync(string email, string name, int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await page.GetByRole(AriaRole.Link, new() { Name = "Sign in instead" }).ClickAsync();
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Name").FillAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Welcome, you've joined the club.")).ToBeVisibleAsync();
        return page;
    }

    private async Task<GameNightDto> NightAsync()
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken))[0];
    }

    private string NightPath(GameNightDto n) => app.ClubLinkPath + "/nights/" + n.Id.Value;

    private static Task WaitUntilLive(IPage page) => Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();

    private static async Task AssertNoSidewaysScroll(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= window.innerWidth + 1"), "The page scrolls sideways.");

    private static async Task Shot(IPage page, string file)
    {
        if (Environment.GetEnvironmentVariable("NIGHT_SHOTS") is { Length: > 0 } dir)
        {
            await page.ScreenshotAsync(new() { Path = Path.Combine(dir, file), FullPage = true });
        }
    }
}
