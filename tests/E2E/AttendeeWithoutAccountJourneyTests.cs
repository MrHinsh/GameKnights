using System.Globalization;
using System.Net;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The club's one link is the full attendee system, with no account (docs/archive/design.md, Club link; spec FR-001,
/// FR-001c, FR-006): every upcoming night, register for any, vote, nominate, see the tables, join by name,
/// and come back from the home page on the same browser, until an organiser resets the link. Every
/// journey here runs with no account.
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
    public async Task The_one_club_link_lists_every_night_and_a_newcomer_registers_for_two_votes_on_one_and_nominates_on_another()
    {
        var nights = await UpcomingAsync();
        Assert.True(nights.Count >= 2, "The sample club has two upcoming nights.");
        var (first, second) = (nights[0], nights[1]);

        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await WaitUntilLive(page);

        // Every upcoming night is listed, one card each (board 17).
        await Assertions.Expect(page.GetByRole(AriaRole.Article)).ToHaveCountAsync(nights.Count);
        await Assertions.Expect(Card(page, first)).ToBeVisibleAsync();
        await Assertions.Expect(Card(page, second)).ToBeVisibleAsync();

        // Register for the first night by typing a name on its page, then vote on it.
        await page.GotoAsync(app.BaseUrl + NightPath(first));
        await WaitUntilLive(page);
        await JoinStep.AddNameAndPickAsync(page, "Rowan");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
        await WaitUntilLive(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Pandemic" }).ClickAsync();
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page.GetByText("Rowan's picks saved.")).ToBeAttachedAsync();

        // The browser remembers Rowan: the second night is one tap.
        await page.GotoAsync(app.BaseUrl + NightPath(second));
        await WaitUntilLive(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "I'm coming" }).ClickAsync();
        // Spec 101: "I'm coming" stays on the Night page and shows "You're coming ✓".
        await Assertions.Expect(page.GetByText("You're coming ✓").First).ToBeVisibleAsync();
        Assert.DoesNotContain("/picks/", page.Url);

        // A fresh load of the list (no live update to wait on) shows both nights as signed up.
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByText("You're Rowan on this device.")).ToBeVisibleAsync();
        await Assertions.Expect(Card(page, first)).ToContainTextAsync("You're coming ✓");
        await Assertions.Expect(Card(page, second)).ToContainTextAsync("You're coming ✓");

        // Host on the second night (host call open) from its page, with a BGG search, no account.
        await page.GotoAsync(app.BaseUrl + NightPath(second));
        await WaitUntilLive(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Host games" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your games (0 of 3)" })).ToBeVisibleAsync();
        await page.GetByLabel("Game name or BoardGameGeek link").FillAsync("Carcassonne");
        await page.GetByRole(AriaRole.Button, new() { Name = "Search", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Nominate Carcassonne" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your games (1 of 3)" })).ToBeVisibleAsync();

        // Back later at the bare site address: this browser is let straight in.
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Nights", Exact = true })).ToBeVisibleAsync();
        Assert.Contains("/n/", page.Url);

        // "Not you?" forgets this device: the home page then asks for the link.
        await page.GetByRole(AriaRole.Link, new() { Name = "Not you? Forget me on this device" }).ClickAsync();
        await Assertions.Expect(page.GetByText("You're Rowan on this device.")).Not.ToBeVisibleAsync();
    }

    private string NightPath(GameNightDto n) => app.ClubLinkPath + "/nights/" + n.Id.Value;

    private static ILocator Card(IPage page, GameNightDto n) => page.GetByRole(AriaRole.Article, new() { Name = When(n) + (n.Name is { Length: > 0 } t ? $" · {t}" : "") });

    [Fact]
    public async Task A_new_person_opens_the_club_link_joins_with_just_a_name_and_lands_on_the_nights()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByText("Already have an account?").GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToBeVisibleAsync();
        await JoinStep.NewAsync(await JoinStep.NightsSheetAsync(page), "Sasha Newcomer");

        await Assertions.Expect(page.GetByText("You're Sasha Newcomer on this device.")).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { NameRegex = new System.Text.RegularExpressions.Regex("^Open ") }).First).ToBeVisibleAsync();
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
    public async Task Resetting_the_club_link_stops_the_old_link_and_the_cookie_it_set()
    {
        var old = app.ClubLinkPath;
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + old);
        await page.GotoAsync(app.BaseUrl + "/");
        Assert.Contains("/n/", page.Url);

        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(TestContext.Current.CancellationToken))[0];
            Assert.True((await scope.ServiceProvider.GetRequiredService<IClubLink>().ResetAsync(organiser, TestContext.Current.CancellationToken)).IsSuccess);
        }

        Assert.False(app.IsCurrentClubLink(old));

        // The old cookie no longer lets the browser in.
        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByText("Get the link from an organiser")).ToBeVisibleAsync();
        Assert.DoesNotContain("/n/", page.Url);

        // The old link itself is refused, and its API too; the new link works.
        await page.GotoAsync(app.BaseUrl + old);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("isn't valid");
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api" + old + "/nights", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api" + app.ClubLinkPath + "/nights", TestContext.Current.CancellationToken)).StatusCode);
    }

    /// <summary>
    /// #45: Home first asks whether the club link this browser came through is current. While it is, the browser goes straight to it
    /// and nothing of Home is read; once it is not, Home shows its welcome. Either way the link is asked about once.
    /// </summary>
    [Fact]
    public async Task Home_asks_about_a_remembered_link_first_and_once_and_is_read_only_when_it_is_shown()
    {
        var context = await app.Browser.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await WaitUntilLive(page);
        await page.CloseAsync();
        var link = $"/api{Uri.UnescapeDataString(app.ClubLinkPath)}/my-name";

        async Task<(System.Net.HttpStatusCode Status, string Html, int Homes, int Links)> OpenHomeAsync()
        {
            using var http = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = new Uri(app.BaseUrl) };
            using var asked = new HttpRequestMessage(HttpMethod.Get, "/");
            asked.Headers.Add("Cookie", string.Join("; ", (await context.CookiesAsync()).Select(c => $"{c.Name}={c.Value}")));
            var (homes, links) = (app.Answers.Asked("/api/home"), app.Answers.Asked(link));
            using var answer = await http.SendAsync(asked, TestContext.Current.CancellationToken);
            var html = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            return (answer.StatusCode, html, app.Answers.Asked("/api/home") - homes, app.Answers.Asked(link) - links);
        }

        var current = await OpenHomeAsync();
        Assert.Equal((HttpStatusCode.Redirect, 0, 1), (current.Status, current.Homes, current.Links));

        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(TestContext.Current.CancellationToken))[0];
            Assert.True((await scope.ServiceProvider.GetRequiredService<IClubLink>().ResetAsync(organiser, TestContext.Current.CancellationToken)).IsSuccess);
        }

        var old = await OpenHomeAsync();
        Assert.Equal((HttpStatusCode.OK, 1, 1), (old.Status, old.Homes, old.Links));
        Assert.Contains("Get the link from an organiser", old.Html);
        Assert.Contains("wl-join", old.Html);
    }

    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
