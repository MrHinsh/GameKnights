using System.Net;
using System.Security.Claims;
using GameKnights.Api.Client.Screens;
using GameKnights.Library.Mcp;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.Mcp;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GameKnights.Tests.Api.Membership;

/// <summary>
/// #190: using the club link makes a person a member (docs/specs/rules.md), whether they sign in before or after, on its
/// pages or by an API call that carries it. An account alone gives nothing, and an old link makes nobody a member.
/// </summary>
public sealed class ClubLinkMakesMembersTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Link => Uri.EscapeDataString(app.ClubLink);

    private Task<(HttpClient Client, Guid Id)> SomeoneNewAsync() =>
        app.NewAccountAsync($"link-{Guid.NewGuid():N}@example.test", $"New {Guid.NewGuid():N}"[..14]);

    private async Task<RoleDto?> RoleAsync(Guid person)
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetRoleAsync(new PersonId(person), Ct);
    }

    /// <summary>
    /// Opens a page. Nothing is asked of its answer: pages are not drawn here, as the app does not listen on an address in
    /// these tests. What the pages show is in tests/E2E/SignedInStateTests.cs.
    /// </summary>
    private static async Task OpenAsync(HttpClient client, string page)
    {
        using var opened = await client.GetAsync(new Uri(page, UriKind.Relative), Ct);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/nights/{night}")]
    public async Task Someone_signed_in_who_opens_the_club_link_is_a_member_from_then_on(string page)
    {
        var (client, id) = await SomeoneNewAsync();
        await client.Get("/api/me/nights").Refused(HttpStatusCode.Forbidden, "members-only");

        await OpenAsync(client, $"/n/{Link}{page.Replace("{night}", app.Night.Value.ToString(), StringComparison.Ordinal)}");

        Assert.Equal(RoleDto.Member, await RoleAsync(id));
        await client.Get("/api/me/nights").Ok();
        await client.Get("/api/collection").Ok();
        await client.Get("/api/games/search?q=ark").Ok();
        await client.Get($"/api/game-nights/{app.Night.Value}/host-call").Ok();
    }

    [Theory]
    [InlineData("/api/n/{link}/nights")]
    [InlineData("/api/collection?link={link}")]
    public async Task An_api_call_that_carries_the_link_makes_them_a_member(string read)
    {
        var (client, id) = await SomeoneNewAsync();
        await client.Get(read.Replace("{link}", Link, StringComparison.Ordinal)).Ok();

        Assert.Equal(RoleDto.Member, await RoleAsync(id));
        await client.Get("/api/collection").Ok();
    }

    [Fact]
    public async Task An_assistants_tool_given_the_link_makes_them_a_member()
    {
        var (client, id) = await SomeoneNewAsync();
        var tools = ToolApi.For(client);
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => CollectionTools.GetCollection(tools, Ct));

        await ClaimTools.ClaimName(tools, Ct, link: app.ClubLink);

        Assert.Equal(RoleDto.Member, await RoleAsync(id));
        Assert.NotNull((await CollectionTools.GetCollection(tools, Ct)).Games);
    }

    /// <summary>The order makes no difference: this browser used the link, then they signed in from another page.</summary>
    [Theory]
    [InlineData("/")]
    [InlineData("/collection")]
    [InlineData("/stats")]
    public async Task Someone_who_opens_the_link_and_then_signs_in_is_a_member(string page)
    {
        // By the page that remembers a name, as a page that is not drawn here loses the cookie it sets.
        var client = await app.AttendeeAsAsync(app.NameOnly["Gus"]);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["email"] = $"after-{Guid.NewGuid():N}@example.test", ["name"] = $"After {Guid.NewGuid():N}"[..14] });
        using (var signedIn = await client.PostAsync(new Uri("/dev/sign-in/new", UriKind.Relative), form, Ct))
        {
            Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        }

        await client.Get("/api/me/nights").Refused(HttpStatusCode.Forbidden, "members-only");
        await OpenAsync(client, page);

        await client.Get("/api/me/nights").Ok();
    }

    [Fact]
    [Covers("POST", "/api/members/{id:guid}/make-organiser")]
    public async Task An_organiser_can_then_make_them_an_organiser()
    {
        var (client, id) = await SomeoneNewAsync();
        await app.Organiser.Post($"/api/members/{id}/make-organiser").Refused(HttpStatusCode.NotFound, "not-a-member");
        await OpenAsync(client, $"/n/{Link}");

        await app.Organiser.Post($"/api/members/{id}/make-organiser").Ok();

        await client.Get("/api/members").Ok();
        await app.Organiser.Post($"/api/members/{id}/step-down").Ok();
    }

    [Fact]
    public async Task A_member_and_an_organiser_who_open_the_link_keep_their_role()
    {
        await OpenAsync(app.Member, $"/n/{Link}");
        await OpenAsync(app.PlainOrganiser, $"/n/{Link}");

        Assert.Equal(RoleDto.Member, await RoleAsync(app.Dana.Value));
        Assert.Equal(RoleDto.Organiser, await RoleAsync(app.Blair.Value));
        await app.PlainOrganiser.Get("/api/members").Ok();
    }

    [Fact]
    public async Task An_old_link_makes_nobody_a_member()
    {
        var (client, id) = await SomeoneNewAsync();
        await OpenAsync(client, "/n/an-old-link");

        await client.Get("/api/n/an-old-link/nights").Refused(HttpStatusCode.NotFound, "link-invalid");
        await client.Get("/api/collection?link=an-old-link").Refused(HttpStatusCode.NotFound, "link-invalid");
        Assert.Null(await RoleAsync(id));
        await client.Get("/api/me/nights").Refused(HttpStatusCode.Forbidden, "members-only");
    }

    /// <summary>An account alone gives nothing, whatever pages they open and whatever the app reads for them.</summary>
    [Fact]
    public async Task Signing_in_alone_makes_nobody_a_member()
    {
        var (client, id) = await SomeoneNewAsync();
        foreach (var page in (string[])["/", "/collection", "/me", "/stats"])
        {
            await OpenAsync(client, page);
        }

        foreach (var read in (string[])["/api/me/nights", $"/api/me/nights/{app.Night.Value}", "/api/collection", "/api/me/club-link"])
        {
            await client.Get(read).Forbidden();
        }

        Assert.Null(await RoleAsync(id));
    }

    /// <summary>A member without an account is known only by the browser that came by the link: any other must use the link.</summary>
    [Fact]
    public async Task A_member_without_an_account_and_with_no_cookie_must_use_the_link()
    {
        await (await app.AttendeeAsAsync(app.NameOnly["Frankie"])).Get("/api/collection").Ok();

        var elsewhere = app.NewClient();
        await elsewhere.Get("/api/collection").Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
        await elsewhere.Get("/api/me/nights").Forbidden();
        await elsewhere.Get($"/api/n/{Link}/nights").Ok();
        // The link in one call is not remembered: the next one without it is refused again.
        await elsewhere.Get("/api/collection").Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
    }

    [Fact]
    public async Task Requests_that_arrive_together_make_one_membership_and_none_fails()
    {
        for (var round = 0; round < 4; round++)
        {
            var (client, id) = await SomeoneNewAsync();
            var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => client.GetAsync(new Uri($"/api/collection?link={Link}", UriKind.Relative), Ct)));

            Assert.All(answers, a => Assert.Equal(HttpStatusCode.OK, a.StatusCode));
            Assert.Equal(RoleDto.Member, await RoleAsync(id));
            var members = await app.Organiser.Get("/api/members").Ok<MembersView>();
            Assert.Equal("Member", Assert.Single(members.Accounts, m => m.Id == id).Role);
        }
    }

    [Fact]
    public async Task Someone_who_joined_by_the_link_and_claimed_a_name_stays_a_member_when_that_is_undone()
    {
        var (client, id) = await SomeoneNewAsync();
        await OpenAsync(client, $"/n/{Link}");
        await client.Post("/api/me/claim-name", new ClaimNameInput(app.NameOnly["Jo"].Value)).Ok();

        await app.Organiser.Post($"/api/members/{id}/undo-merge").Ok();

        Assert.Equal(RoleDto.Member, await RoleAsync(id));
        await client.Get("/api/me/nights").Ok();
    }

    /// <summary>The cookie still says which sign-in it was issued for, so it finds the person again after the database is replaced.</summary>
    [Theory]
    [InlineData("/n/{link}")]
    [InlineData("/join/{link}")]
    public async Task Joining_keeps_the_rest_of_their_sign_in(string page)
    {
        var (client, id) = await SomeoneNewAsync();
        using var opened = await client.GetAsync(new Uri(page.Replace("{link}", Link, StringComparison.Ordinal), UriKind.Relative), Ct);
        using var next = await client.GetAsync(new Uri("/api/me", UriKind.Relative), Ct);

        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var start = options.Cookie.Name + "=";
        var issued = new[] { opened, next }
            .SelectMany(r => r.Headers.TryGetValues("Set-Cookie", out var set) ? set : [])
            .Last(c => c.StartsWith(start, StringComparison.Ordinal));
        var principal = options.TicketDataFormat.Unprotect(Uri.UnescapeDataString(issued[start.Length..issued.IndexOf(';', StringComparison.Ordinal)]))!.Principal;

        Assert.True(principal.IsInRole("Member"));
        Assert.Equal(id.ToString(), principal.FindFirstValue("person_id"));
        Assert.NotNull(SignInIdentityClaims.Read(principal));
    }
}
