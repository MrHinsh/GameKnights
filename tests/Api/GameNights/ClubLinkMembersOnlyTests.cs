using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using ModelContextProtocol;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>
/// Someone signed in who is not a member sees and does nothing in the club, with or without the club link (rules.md, Taking
/// part). With the link they can still say which name is theirs. Someone not signed in uses the link as before.
/// </summary>
public sealed class ClubLinkMembersOnlyTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string Link => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}";

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    [Covers("GET", "/api/n/{link}/my-name")]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    [Covers("GET", "/api/n/{link}/games/search")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/tables")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}")]
    public async Task Every_read_through_the_link_is_refused_to_someone_signed_in_who_is_not_a_member()
    {
        var (client, id) = await app.NewAccountAsync("link-reads@example.test", "Link Reader");
        var frankie = app.NameOnly["Frankie"].Value;
        var night = $"nights/{app.Night.Value}";

        foreach (var read in new[]
        {
            "nights", $"my-name?you={id}", "people/suggest?q=Fr", "games/search?q=Pandemic", night, $"{night}?openAs=Guided", $"{night}/tables",
            $"{night}/ballots/{id}", $"{night}/ballots/{frankie}", $"{night}/host-call/{id}", $"{night}/host-call/{frankie}",
        })
        {
            await client.Get($"{Link}/{read}").Refused(HttpStatusCode.Forbidden, "members-only");
            // Who asks comes before the link, so an old one is refused the same way.
            await client.Get($"/api/n/an-old-link/{read}").Refused(HttpStatusCode.Forbidden, "members-only");
        }
    }

    [Fact]
    [Covers("POST", "/api/n/{link}/people")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/registrations")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/registrations/{personId:guid}")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/ballots/{personId:guid}")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/games/{gameId:guid}")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/preferred")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/players")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/expansions")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/expansions")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/teaching")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/table-teach")]
    [Covers("PUT", "/api/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}/tutorial")]
    public async Task Every_change_through_the_link_is_refused_to_someone_signed_in_who_is_not_a_member_and_saves_nothing()
    {
        var (client, id) = await app.NewAccountAsync("link-changes@example.test", "Link Changer");
        var jo = app.NameOnly["Jo"].Value;
        var night = $"{Link}/nights/{app.NextNight.Value}";
        var own = new { name = "Lantern Lane", minPlayers = 2, maxPlayers = 4, playingTimeMinutes = 30 };
        // Someone not signed in still does it all: Jo comes, and brings a game, by the link alone.
        await app.Anonymous.Post($"{night}/registrations", new { personId = jo }).Ok();
        var brought = Assert.Single((await app.Anonymous.Post($"{night}/host-call/{jo}/nominations", new { preferred = false, notOnBgg = own }).Ok<HostCallView>()).Mine);

        async Task<string> SavedAsync() =>
            (await app.Member.Get(night).Ok()).GetRawText()
            + (await app.Anonymous.Get($"{night}/host-call/{jo}").Ok()).GetRawText()
            + (await app.Anonymous.Get($"{Link}/people/suggest?q=Nosuch").Ok()).GetRawText();
        var before = await SavedAsync();

        var refusals = new List<Task>();
        void Refused(Task<HttpResponseMessage> change) => refusals.Add(change.Refused(HttpStatusCode.Forbidden, "members-only"));
        Refused(client.Post($"{Link}/people", new { name = "Nosuch Name" }));
        Refused(client.Post($"{night}/registrations", new { name = "Nosuch Other" }));
        foreach (var person in new[] { id, jo })
        {
            var (host, nomination) = ($"{night}/host-call/{person}", $"{night}/host-call/{person}/nominations/{brought.NominationId}");
            Refused(client.Post($"{night}/registrations", new { personId = person }));
            Refused(client.Delete($"{night}/registrations/{person}"));
            Refused(client.Put($"{night}/ballots/{person}", new BallotInput([], [], [], AnyGame: true)));
            Refused(client.Post($"{host}/nominations", new { preferred = false, notOnBgg = own }));
            Refused(client.Put($"{host}/games/{brought.Game.Id}", own with { name = "Changed" }));
            Refused(client.Post($"{nomination}/preferred"));
            Refused(client.Put($"{nomination}/players", new { minPlayers = 3, maxPlayers = 3 }));
            Refused(client.Post($"{nomination}/expansions", new { name = "More Lanterns" }));
            Refused(client.Delete($"{nomination}/expansions?name=More%20Lanterns"));
            Refused(client.Put($"{nomination}/teaching", new { teaching = "WillingToTeach" }));
            Refused(client.Put($"{nomination}/table-teach", new { on = true }));
            Refused(client.Put($"{nomination}/tutorial", new { tutorialLink = "https://example.test/rules" }));
            Refused(client.Delete(nomination));
        }

        await Task.WhenAll(refusals);
        Assert.Equal(before, await SavedAsync());
        await app.Anonymous.Delete($"{night}/host-call/{jo}/nominations/{brought.NominationId}").Ok();
    }

    /// <summary>The one thing the link still gives them: to say which name is theirs, which makes them a member.</summary>
    [Fact]
    [Covers("GET", "/api/me/claim-name")]
    [Covers("POST", "/api/me/claim-name")]
    public async Task Someone_signed_in_who_is_not_a_member_can_still_say_which_name_is_theirs_with_the_link()
    {
        var name = (await app.Anonymous.Post($"{Link}/people", new { name = "Wren Linkname" }).Ok<PersonView>()).Id;
        var (client, _) = await app.NewAccountAsync("link-claims@example.test", "Wren Linkname Account");
        await client.Get($"{Link}/nights").Refused(HttpStatusCode.Forbidden, "members-only");

        var tools = ToolApi.For(client);
        await Assert.ThrowsAsync<McpException>(() => GameKnights.People.Mcp.ClaimTools.ClaimName(tools, Ct, link: "an-old-link"));
        Assert.Contains((await GameKnights.People.Mcp.ClaimTools.ClaimName(tools, Ct, link: app.ClubLink)).Names, n => n.Id == name);
        Assert.False((await GameKnights.People.Mcp.ClaimTools.ClaimName(tools, Ct, personId: name, link: app.ClubLink)).Show);

        await client.Get($"{Link}/nights").Ok();
    }
}
