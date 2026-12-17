using System.Net;
using GameKnights.Membership.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// T198: the pages that have no journey of their own (rows M01, M08; pages P01, P22 to P24, P26). Home for a
/// visitor and a member, the notice page, the not-found page, an organiser page opened signed out, and an unknown
/// API path. No operation or tool of their own.
/// </summary>
[Collection(AppCollection.Name)]
[Trait("Category", "E2E")]
public class PublicPagesTests(RunningApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<IPage> VisitorAsync(string path)
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + path);
        return page;
    }

    private async Task<string> ClubNameAsync()
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetClubSettingsAsync(Ct)).Name;
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task Home_shows_a_visitor_the_clubs_name_and_the_Sign_in_link()
    {
        var name = await ClubNameAsync();
        Assert.False(string.IsNullOrWhiteSpace(name));
        var page = await VisitorAsync("/");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = name, Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true }).First).ToHaveAttributeAsync("href", "/sign-in");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your pages" })).ToHaveCountAsync(0);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task Home_shows_a_member_the_Your_pages_tiles()
    {
        var page = await VisitorAsync("/sign-in");
        await page.GetByRole(AriaRole.Button, new() { Name = "Dana Player" }).ClickAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        await page.GotoAsync(app.BaseUrl + "/");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Your pages", Level = 2 })).ToBeVisibleAsync();
        var tiles = page.Locator("ul[aria-labelledby=yours]");
        await Assertions.Expect(tiles.GetByRole(AriaRole.Link, new() { Name = "Past nights" })).ToHaveAttributeAsync("href", "/past-nights");
        await Assertions.Expect(tiles.GetByRole(AriaRole.Link, new() { Name = "My account" })).ToHaveAttributeAsync("href", "/me");
        // A member who isn't an organiser sees no Organise tiles.
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Organise" })).ToHaveCountAsync(0);
    }

    [Theory]
    [Trait("Category", "E2E")]
    [InlineData("invite-invalid", "Link not valid", "This link isn't valid any more.")]
    [InlineData("no-such-code", "That didn't work", "Something went wrong with that link.")]
    public async Task A_notice_shows_its_wording_in_the_clubs_layout(string code, string title, string message)
    {
        var page = await VisitorAsync("/notice/" + code);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = title, Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(".lead")).ToContainTextAsync(message);
        // The shared layout: its main landmark and its header.
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
        await Assertions.Expect(page.Locator("header")).ToBeAttachedAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Back to the club's home page" })).ToHaveAttributeAsync("href", "/");
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task An_unknown_address_answers_404_with_Page_not_found()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        var response = await page.GotoAsync(app.BaseUrl + "/no-such-page-here");

        Assert.Equal((int)HttpStatusCode.NotFound, response!.Status);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Page not found", Level = 1 })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#main")).ToBeAttachedAsync();
    }

    // #56, FR-001: signed out, an organiser page goes straight to sign-in and back (Martin's decision of 2026-12-15;
    // "Sign in first" is retired). This run uses the development sign-in, /dev/sign-in; the hosted /auth/sign-in
    // redirect is covered by tests/Integration/SignInChallengeTests.cs.
    [Fact]
    [Trait("Category", "E2E")]
    public async Task An_organiser_page_opened_signed_out_goes_to_sign_in_and_back()
    {
        var page = await VisitorAsync("/organiser/members");

        Assert.StartsWith(app.BaseUrl + "/dev/sign-in?ReturnUrl=%2Forganiser%2Fmembers", page.Url, StringComparison.Ordinal);
        await Assertions.Expect(page.GetByText("Sign in first")).ToHaveCountAsync(0);

        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/organiser/members");
        Assert.Equal(app.BaseUrl + "/organiser/members", page.Url);
    }

    [Fact]
    [Trait("Category", "E2E")]
    public async Task An_unknown_api_path_answers_problem_details_404()
    {
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl + "/") };
        var response = await http.GetAsync("api/no-such-endpoint", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("\"status\":404", body.Replace(" ", ""), StringComparison.Ordinal);
    }
}
