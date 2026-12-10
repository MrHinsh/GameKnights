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
/// from its sign-in, a signed-in account that isn't a member can open a night, and the club link's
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
    public async Task A_signed_in_account_that_is_not_a_member_sees_the_night()
    {
        var page = await SignInAsSomeoneNewAsync($"night-{Guid.NewGuid():N}@example.test");

        await page.GotoAsync(app.BaseUrl + app.NightPath);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Who's coming and their picks" })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Loading" })).Not.ToBeVisibleAsync();

        // A night that isn't coming up says so instead of loading for ever.
        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath + "/nights/" + Guid.NewGuid());
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync("isn't coming up");
        await Assertions.Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Loading" })).Not.ToBeVisibleAsync();
    }

    [Fact]
    public async Task The_account_boxes_show_the_signed_in_links()
    {
        var page = await SignInAsSomeoneNewAsync($"boxes-{Guid.NewGuid():N}@example.test");

        await page.GotoAsync(app.BaseUrl + app.ClubLinkPath);

        var account = page.GetByRole(AriaRole.Region, new() { Name = "With an account" });
        await Assertions.Expect(account.GetByRole(AriaRole.Link, new() { Name = "Your emails" })).ToHaveAttributeAsync("href", "/me/channels");
        await Assertions.Expect(account.GetByRole(AriaRole.Link, new() { Name = "Your profile" })).ToBeVisibleAsync();
        await Assertions.Expect(account).Not.ToContainTextAsync("Login required");
        await Assertions.Expect(account).Not.ToContainTextAsync("Organiser tools");

        var organiser = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await organiser.GotoAsync(app.BaseUrl + "/dev/sign-in");
        await organiser.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await organiser.GotoAsync(app.BaseUrl + app.ClubLinkPath);
        var tools = organiser.GetByRole(AriaRole.Region, new() { Name = "With an account" }).GetByRole(AriaRole.Link, new() { Name = "Organiser tools" });
        await Assertions.Expect(tools).ToHaveAttributeAsync("href", "/organiser");
    }
}
