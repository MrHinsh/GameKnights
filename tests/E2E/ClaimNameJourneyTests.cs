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
        await JoinStep.AddNameAndPickAsync(pat, name);
        await pat.WaitForURLAsync(new Regex("/picks/"));

        // Later Pat signs in with an account spelt a little differently and opens the night: a card over the
        // night suggests the closest names (UX-0003), never accounts and never the whole list.
        var account = $"Morgen{tag.ToLowerInvariant()}";
        var me = await SignInAsync($"pat{width}@example.com", account, width, height);
        await Assertions.Expect(me.GetByRole(AriaRole.Heading, new() { Name = "Join name" })).Not.ToBeVisibleAsync();
        await me.GotoAsync(app.BaseUrl + NightPath(night));
        await WaitUntilLive(me);
        var step = me.GetByRole(AriaRole.Dialog, new() { Name = "Are you one of these people?" });
        await Assertions.Expect(step).ToBeVisibleAsync();
        await Assertions.Expect(me.Locator("#night-title")).ToBeVisibleAsync(); // the night is under the card, not replaced by it
        var names = step.GetByRole(AriaRole.List).GetByRole(AriaRole.Button);
        await Assertions.Expect(step.GetByRole(AriaRole.List, new() { Name = "Suggested names" }).GetByRole(AriaRole.Button, new() { Name = name, Exact = true })).ToBeVisibleAsync();
        Assert.InRange(await names.CountAsync(), 1, 5);
        await Assertions.Expect(step.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" })).ToHaveCountAsync(0);
        await Assertions.Expect(step.GetByRole(AriaRole.Button, new() { Name = "None of these, I'm new" })).ToBeVisibleAsync();
        await Shot(me, $"claim-suggestions-{width}.png");

        // Typing narrows the list to matches; something no one is called matches nothing.
        var search = step.GetByLabel("Type your name");
        await search.FillAsync("zzqx");
        await Assertions.Expect(step.GetByText("No name on the list matches that.")).ToBeVisibleAsync();
        await Assertions.Expect(names).ToHaveCountAsync(0);
        await search.FillAsync(name[..6]);
        await Assertions.Expect(step.GetByRole(AriaRole.List, new() { Name = "Matching names" }).GetByRole(AriaRole.Button, new() { Name = name, Exact = true })).ToBeVisibleAsync();
        Assert.InRange(await names.CountAsync(), 1, 8);
        await Shot(me, $"claim-search-{width}.png");

        // Picking asks first.
        await step.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();
        var confirm = me.GetByRole(AriaRole.Dialog, new() { Name = $"You're {name}?" });
        await Assertions.Expect(confirm).ToContainTextAsync("Your past sign-ups and votes become yours.");
        await Shot(me, $"claim-confirm-{width}.png");
        await confirm.GetByRole(AriaRole.Button, new() { Name = "Yes, that's me" }).ClickAsync();
        await Assertions.Expect(me.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await JoinStep.ShowPeopleAsync(me);
        var who = me.GetByRole(AriaRole.Region, new() { Name = "Who's coming" });
        await Assertions.Expect(who).ToContainTextAsync(new Regex($"You · {account}"));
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

    /// <summary>
    /// The sheet reads its night again until the name's sign-ups have moved, a read that fails not counting as moved. The Night
    /// page reads nothing for those tries: its heading once when the name is claimed and once when they are over.
    /// </summary>
    [Fact]
    public async Task Claiming_a_name_in_Sheet_view_never_reads_the_whole_night()
    {
        var night = await NightAsync();
        const string name = "Robinsheet";
        const string account = "Robynsheet";
        var robin = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await robin.GotoAsync(app.BaseUrl + NightPath(night));
        await WaitUntilLive(robin);
        await JoinStep.AddNameAndPickAsync(robin, name);
        await robin.WaitForURLAsync(new Regex("/picks/"));

        var me = await SignInAsync("robin-sheet@example.com", account, 1280, 900);
        await me.GotoAsync(app.BaseUrl + NightPath(night) + "?view=whole-night");
        await WaitUntilLive(me);
        var mine = me.Locator(".sv-card").Filter(new() { HasText = account });
        await Assertions.Expect(mine).ToHaveCountAsync(0);
        await me.GetByRole(AriaRole.Dialog, new() { Name = "Are you one of these people?" }).GetByRole(AriaRole.Button, new() { Name = name, Exact = true }).ClickAsync();
        var yes = me.GetByRole(AriaRole.Dialog, new() { Name = $"You're {name}?" }).GetByRole(AriaRole.Button, new() { Name = "Yes, that's me" });
        await Assertions.Expect(yes).ToBeVisibleAsync();

        var (whole, sheet) = (Uri.UnescapeDataString("/api" + NightPath(night)), $"/api/nights/{night.Id.Value}/democracy");
        var (wholeBefore, sheetBefore) = (app.Answers.Asked(whole), app.Answers.Asked(sheet));
        app.Answers.RefuseNext(sheet, "Restarting");
        await yes.ClickAsync();
        // Their own card always shows, once the sign-up is theirs.
        await Assertions.Expect(mine.First).ToBeAttachedAsync(new() { Timeout = 20_000 });
        for (var tries = 0; tries < 50 && app.Answers.Asked(whole) < wholeBefore + 2; tries++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        // Longer than the time between two tries, so one more would show.
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.Equal(wholeBefore + 2, app.Answers.Asked(whole));
        Assert.True(app.Answers.Asked(sheet) >= sheetBefore + 2, "The sheet was not read again after the read that failed.");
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
        var step = me.GetByRole(AriaRole.Dialog, new() { Name = "Are you one of these people?" });
        await Assertions.Expect(step.GetByRole(AriaRole.Button, new() { Name = "None of these, I'm new" })).ToBeVisibleAsync();
        await Shot(me, $"claim-none-{width}.png");
        await step.GetByRole(AriaRole.Button, new() { Name = "None of these, I'm new" }).ClickAsync();
        await Assertions.Expect(step).ToHaveCountAsync(0);

        await me.ReloadAsync();
        await WaitUntilLive(me);
        await Assertions.Expect(me.GetByRole(AriaRole.Heading, new() { Name = "Are you one of these people?" })).ToHaveCountAsync(0);

        // The operation never returns the whole list: suggestions at most 5, a search at most 8 (UX-0003).
        var fresh = await SignInAsync($"fresh{width}@example.com", "A", width, height);
        var all = await fresh.APIRequest.GetAsync(app.BaseUrl + "/api/me/claim-name?q=a");
        Assert.True(all.Ok);
        using (var doc = System.Text.Json.JsonDocument.Parse(await all.TextAsync()))
        {
            Assert.InRange(Names(doc.RootElement).GetArrayLength(), 0, 8);
        }

        // One answer only: a second claim is refused.
        var again = await me.APIRequest.PostAsync(app.BaseUrl + "/api/me/claim-name", new() { DataObject = new { none = true } });
        Assert.False(again.Ok);
    }

    private static System.Text.Json.JsonElement Names(System.Text.Json.JsonElement root) =>
        (root.TryGetProperty("value", out var v) ? v : root).GetProperty("names");

    private async Task<IPage> SignInAsync(string email, string name, int width, int height)
    {
        var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await page.GetByText("Already have an account?").GetByRole(AriaRole.Link, new() { Name = "Sign in" }).ClickAsync();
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
