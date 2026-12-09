using System.Globalization;
using System.Net;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The club's link is the full attendee system, with no account (docs/design.md, Open link; spec FR-001,
/// FR-001c, FR-006): every upcoming night, register for any, vote, nominate, join by name through the
/// invite, and come back from the home page on the same browser. Every journey here runs with no account.
/// </summary>
[Collection(AppCollection.Name)]
public class AttendeeWithoutAccountJourneyTests(RunningApp app)
{
    private async Task<IReadOnlyList<GameNightDto>> UpcomingAsync()
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(TestContext.Current.CancellationToken);
    }

    private static string When(GameNightDto n) => n.Date.ToString("dddd d MMMM", CultureInfo.InvariantCulture);

    [Fact]
    public async Task The_open_link_lists_every_night_and_a_newcomer_registers_for_two_votes_and_nominates_with_search()
    {
        var nights = await UpcomingAsync();
        Assert.True(nights.Count >= 2, "The sample club has two upcoming nights.");
        var (first, second) = (nights[0], nights[1]);

        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.OpenLinkPath);
        await WaitUntilLive(page);

        // Every upcoming night is listed.
        var list = page.GetByRole(AriaRole.List, new() { Name = "Game nights" });
        await Assertions.Expect(list.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(nights.Count);
        await Assertions.Expect(list).ToContainTextAsync(When(first));
        await Assertions.Expect(list).ToContainTextAsync(When(second));

        // Register for the link's own night by typing a name, then vote on it.
        await page.GetByLabel("Not on the list? Type your name").FillAsync("Rowan");
        await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Rowan's picks" })).ToBeVisibleAsync();
        await page.GetByLabel("1st").SelectOptionAsync(new SelectOptionValue { Label = "Pandemic" });
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText("Rowan's picks saved.")).ToBeAttachedAsync();

        // The browser remembers Rowan: register for the second night in one tap.
        await Assertions.Expect(page.GetByText("You're Rowan on this device.")).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = $"Register for {When(second)}" }).ClickAsync();
        await Assertions.Expect(list.GetByRole(AriaRole.Listitem).Filter(new() { HasText = When(second) })).ToContainTextAsync("You're coming");
        await Assertions.Expect(list.GetByRole(AriaRole.Listitem).Filter(new() { HasText = When(first) })).ToContainTextAsync("You're coming");

        // Nominate for the second night (host call open) with a BGG search, no account.
        var hostCall = await page.GetByRole(AriaRole.Link, new() { Name = $"Nominate games for {When(second)}" }).GetAttributeAsync("href");
        await page.GotoAsync(app.BaseUrl + hostCall);
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your games (0 of 3)" })).ToBeVisibleAsync();
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Carcassonne");
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your games (1 of 3)" })).ToBeVisibleAsync();

        // Features that need an account are shown, locked.
        await page.GotoAsync(app.BaseUrl + app.OpenLinkPath);
        var locked = page.GetByRole(AriaRole.List, new() { Name = "With an account" });
        await Assertions.Expect(locked).ToContainTextAsync("Your emails");
        await Assertions.Expect(locked).ToContainTextAsync("Login required");

        // Back later at the bare site address: this browser is let straight in.
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByRole(AriaRole.List, new() { Name = "Game nights" })).ToBeVisibleAsync();
        Assert.Contains("/n/", page.Url);

        // "Not you?" forgets this device: the home page then asks for the link.
        await page.GetByRole(AriaRole.Link, new() { Name = "Not you? Forget me on this device" }).ClickAsync();
        await Assertions.Expect(page.GetByText("You're Rowan on this device.")).Not.ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_new_person_joins_through_the_invite_with_just_a_name_and_lands_on_the_nights()
    {
        string invite;
        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(TestContext.Current.CancellationToken))[0];
            invite = (await scope.ServiceProvider.GetRequiredService<IInvitations>().GetInviteAsync(organiser, TestContext.Current.CancellationToken)).Value!;
        }

        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/join/" + invite);
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Sign in instead" })).ToBeVisibleAsync();
        await page.GetByLabel("Your name", new() { Exact = true }).FillAsync("Sasha Newcomer");
        await page.GetByRole(AriaRole.Button, new() { Name = "Join", Exact = true }).ClickAsync();

        await Assertions.Expect(page.GetByText("You're Sasha Newcomer on this device.")).ToBeVisibleAsync();
        var list = page.GetByRole(AriaRole.List, new() { Name = "Game nights" });
        await Assertions.Expect(list.GetByRole(AriaRole.Button, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Register for ") }).First).ToBeVisibleAsync();
    }

    [Fact]
    public async Task With_no_cookie_and_no_link_the_home_page_says_to_get_the_link_and_shows_no_nights()
    {
        using var http = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = new Uri(app.BaseUrl) };
        var response = await http.GetAsync("/", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("Get the link from an organiser", html);
        Assert.DoesNotContain("Game nights", html);
        Assert.DoesNotContain("Register", html);
    }

    [Fact]
    public async Task A_cookie_from_a_replaced_link_no_longer_lets_the_browser_in()
    {
        var nights = await UpcomingAsync();
        var last = nights[^1];
        string link;
        using (var scope = app.Services.CreateScope())
        {
            link = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetOpenLinkTokenAsync(last.Id, TestContext.Current.CancellationToken);
        }

        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/n/" + link);
        await page.GotoAsync(app.BaseUrl + "/");
        Assert.Contains("/n/", page.Url);

        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(TestContext.Current.CancellationToken))[0];
            Assert.True((await scope.ServiceProvider.GetRequiredService<IManageOpenLink>().ReplaceAsync(last.Id, organiser, TestContext.Current.CancellationToken)).IsSuccess);
        }

        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByText("Get the link from an organiser")).ToBeVisibleAsync();
        Assert.DoesNotContain("/n/", page.Url);
    }

    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
