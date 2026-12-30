using System.Security.Claims;
using GameKnights.People.Contracts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The signed-in state is always the real one: a cookie left over from a replaced database is re-resolved
/// from its sign-in, a signed-in account becomes a member by opening the club link, before or after signing in, and the club link's
/// account boxes show the signed-in links.
/// </summary>
[Collection(AppCollection.Name)]
public class SignedInStateTests(RunningApp app)
{
    /// <summary>A browser holding a club cookie with these claims, as if issued earlier.</summary>
    private async Task<IPage> WithCookieAsync(params Claim[] claims)
    {
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddDays(1) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        var context = await app.Browser.NewContextAsync();
        await context.AddCookiesAsync([new Cookie { Name = "club", Value = options.TicketDataFormat.Protect(ticket), Url = app.BaseUrl }]);
        return await context.NewPageAsync();
    }

    private async Task<IPage> SignInAsSomeoneNewAsync(string email)
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/dev/sign-in");
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByLabel("Name").FillAsync("Newcomer " + Guid.NewGuid().ToString("N")[..6]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/");
        Assert.Contains("not a club member yet", await page.InnerTextAsync("main"), StringComparison.Ordinal);
        return page;
    }

    [Fact]
    public async Task A_cookie_whose_person_is_gone_signs_in_as_the_person_its_sign_in_is_linked_to()
    {
        // The database was replaced: the cookie's person id no longer exists, but its sign-in is Alex's.
        var page = await WithCookieAsync(
            new Claim("person_id", Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, "Old Alex"),
            new Claim(SignInIdentityClaims.ProviderClaim, "development"),
            new Claim(SignInIdentityClaims.SubjectClaim, "alex@example.test"));

        await page.GotoAsync(app.BaseUrl + "/");

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Organise", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("not a club member yet")).Not.ToBeVisibleAsync();
        // The cookie was reissued for Alex: the organiser pages open.
        await page.GotoAsync(app.BaseUrl + "/organiser/members");
        await Assertions.Expect(page.GetByRole(AriaRole.Textbox, new() { Name = "Club link", Exact = true })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A_cookie_whose_person_is_gone_and_whose_sign_in_matches_nobody_is_signed_out()
    {
        var page = await WithCookieAsync(
            new Claim("person_id", Guid.NewGuid().ToString()),
            new Claim(SignInIdentityClaims.ProviderClaim, "development"),
            new Claim(SignInIdentityClaims.SubjectClaim, "nobody-" + Guid.NewGuid().ToString("N") + "@example.test"));

        await page.GotoAsync(app.BaseUrl + "/");

        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("not a club member yet")).Not.ToBeVisibleAsync();
        Assert.DoesNotContain(await page.Context.CookiesAsync(), c => c.Name == "club");
    }

    [Fact]
    public async Task Home_tells_an_account_that_is_not_a_member_how_to_join_and_doing_it_joins_them()
    {
        var page = await SignInAsSomeoneNewAsync($"joins-{Guid.NewGuid():N}@example.test");

        await Assertions.Expect(page.GetByText("You're signed in but not a club member yet. To join, open the club's link that the organisers share in the WhatsApp group.", new() { Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("To sign up and pick games, use the club link the organisers share in WhatsApp.", new() { Exact = true })).ToBeVisibleAsync();
        // The board has the one Help card, closed, straight under the heading.
        await Assertions.Expect(page.Locator("main .home-head + details.help-card > summary")).ToHaveTextAsync("Help · Home");
        await Assertions.Expect(page.GetByRole(AriaRole.Note)).ToHaveCountAsync(0);

        // Exactly what the sentence says: open the link. That page already has them as a member (#190).
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Stats", Exact = true })).ToBeVisibleAsync(); // only members have it

        await page.GotoAsync(app.BaseUrl + "/");
        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Stats", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("not a club member yet")).ToHaveCountAsync(0);
        await page.GotoAsync(app.BaseUrl + "/collection");
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Collection", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("not a club member yet")).ToHaveCountAsync(0);
    }

    /// <summary>The address is read the same way whatever its case, by what joins them and by what remembers the link.</summary>
    [Theory]
    [InlineData("/n/")]
    [InlineData("/N/")]
    public async Task Someone_who_opened_the_club_link_and_then_signs_in_elsewhere_is_a_member(string typed)
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await page.GotoAsync(app.BaseUrl + typed + app.ClubLinkPath["/n/".Length..]);
        await page.GotoAsync(app.BaseUrl + "/dev/sign-in");
        await page.GetByLabel("Email").FillAsync($"after-{Guid.NewGuid():N}@example.test");
        await page.GetByLabel("Name").FillAsync("Newcomer " + Guid.NewGuid().ToString("N")[..6]);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/");

        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Stats", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText("not a club member yet")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task A_signed_in_account_that_was_not_a_member_sees_the_night()
    {
        var page = await SignInAsSomeoneNewAsync($"night-{Guid.NewGuid():N}@example.test");

        await page.GotoAsync(app.BaseUrl + app.NightPath);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Who's coming" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Loading" })).Not.ToBeVisibleAsync();

        // A night that isn't coming up says so instead of loading for ever.
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + Guid.NewGuid());
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("isn't coming up");
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Loading" })).Not.ToBeVisibleAsync();
    }

    [Fact]
    public async Task Signed_in_the_account_links_are_in_the_header_not_on_the_nights()
    {
        // Boards 1 and 17 (FR-055c, FR-055d): sign-in and the account's pages are in layout C's header and Me menu.
        var page = await SignInAsSomeoneNewAsync($"boxes-{Guid.NewGuid():N}@example.test");

        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Nights", Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Join name" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Region, new() { Name = "With an account" })).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Organise" })).ToHaveCountAsync(0);

        var organiser = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await organiser.GotoAsync(app.BaseUrl + "/dev/sign-in");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await organiser.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await Assertions.Expect(organiser.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Organise" })).ToHaveAttributeAsync("href", "/organiser");
    }
}
