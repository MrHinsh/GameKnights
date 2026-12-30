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
/// from its sign-in, a signed-in account that isn't a member is shown nothing of the club, and the club link's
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
        var email = $"joins-{Guid.NewGuid():N}@example.test";
        var page = await SignInAsSomeoneNewAsync(email);

        await Assertions.Expect(page.GetByText("You're signed in but not a club member yet. Sign out, open the club's link that the organisers share in the WhatsApp group, then press Sign in there to join.", new() { Exact = true })).ToBeVisibleAsync();

        // Exactly what the sentence says: sign out, the link, then Sign in there.
        await page.GetByRole(AriaRole.Banner).Locator("[popovertarget=me-menu]").ClickAsync();
        await page.GetByRole(AriaRole.Navigation, new() { Name = "Me" }).GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true })).ToBeVisibleAsync();
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await page.GetByLabel("Email").FillAsync(email);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
        await page.WaitForURLAsync(app.BaseUrl + "/?joined=1");
        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Stats", Exact = true })).ToBeVisibleAsync(); // only members have it
        await Assertions.Expect(page.GetByText("not a club member yet")).ToHaveCountAsync(0);
    }

    /// <summary>Someone signed in who is not a member sees nothing of the club (rules.md, Taking part): each page of it says so, in Home's words, and shows nothing else.</summary>
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Every_page_of_the_club_shows_someone_who_is_not_a_member_only_that(int width, int height)
    {
        const string told = "You're signed in but not a club member yet. Sign out, open the club's link that the organisers share in the WhatsApp group, then press Sign in there to join.";
        var page = await SignInAsSomeoneNewAsync($"night-{Guid.NewGuid():N}@example.test");
        await page.SetViewportSizeAsync(width, height);
        var (link, night) = (app.ClubLinkPath, app.NightPath);

        foreach (var path in new[]
        {
            link, link + "?night=" + night.Split('/')[^1], night, night + "?view=whole-night", night + "?view=guided", night + "/tables", night + "/host",
            night + "/picks/" + Guid.NewGuid(), link + "/nights/" + Guid.NewGuid(), "/n/an-old-link", link + "/no-such-page",
            "/past-nights", "/past-nights/2026-11-30", "/collection", "/stats", "/host-call", "/organiser", "/organiser/build-tables", "/admin/theme",
        })
        {
            await page.GotoAsync(app.BaseUrl + path);
            Assert.True(told == (await page.InnerTextAsync("main")).Trim(), $"{path} shows: {await page.InnerTextAsync("main")}");
            await Assertions.Expect(page.Locator("main button, main a, main input")).ToHaveCountAsync(0);
        }

        // Reached by a link on the site, not only by its address.
        await page.GotoAsync(app.BaseUrl + "/me");
        await page.EvaluateAsync("href => { const a = document.createElement('a'); a.href = href; a.textContent = 'To the night'; document.querySelector('main').prepend(a); }", night);
        await page.GetByRole(AriaRole.Link, new() { Name = "To the night" }).ClickAsync();
        await Assertions.Expect(page.Locator("main")).ToHaveTextAsync(told);
    }

    [Fact]
    public async Task A_night_that_is_not_coming_up_says_so_instead_of_loading_for_ever()
    {
        var page = await (await app.Browser.NewContextAsync()).NewPageAsync();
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

        await Assertions.Expect(page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Nights", Exact = true })).ToBeVisibleAsync();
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
