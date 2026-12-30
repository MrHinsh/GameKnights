using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.Library.Mcp;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;

namespace GameKnights.Tests.Api;

/// <summary>
/// #113: the games the club's members want to play, and the collection beside them, over HTTP and as an assistant's
/// tools: for the club's members and everyone holding its current link.
/// </summary>
public sealed class WantToPlayApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Reads = ["/api/collection", "/api/collection/count", "/api/want-to-play"];

    /// <summary>Casey owns 900001; Casey and Dana want 900002, which nobody owns; Dana also wants 900003 and 900001.</summary>
    private async Task RecordAsync()
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GamesDbContext>();
        if (db.MemberCollections.Any(c => c.BggUsername == "casey-wants"))
        {
            return;
        }

        db.MemberCollections.RemoveRange(db.MemberCollections.ToList());
        await db.SaveChangesAsync(Ct);
        var now = DateTimeOffset.UtcNow;
        var casey = MemberCollection.Start(app.Casey, "casey-wants", now);
        casey.Merge([new CollectionItem(900001, "Ark Nova", true, false), new CollectionItem(900002, "Zoo Vadis", false, true)], now);
        var dana = MemberCollection.Start(app.Dana, "dana-wants", now);
        dana.Merge([new CollectionItem(900002, "Zoo Vadis", false, true), new CollectionItem(900003, "brass", false, true), new CollectionItem(900001, "Ark Nova", false, true)], now);
        db.MemberCollections.AddRange(casey, dana);
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    [Covers("GET", "/api/want-to-play")]
    public async Task Every_wanted_game_shows_most_wanted_first_then_by_name_with_who_wants_it()
    {
        await RecordAsync();

        var all = await app.Member.Get("/api/want-to-play").Ok<ClubWantToPlayView>();
        Assert.Equal(["Zoo Vadis", "Ark Nova", "brass"], all.Games.Select(g => g.Name));
        Assert.Equal((3, 1, 24), (all.Total, all.Page, all.PageSize));
        Assert.Equal(["Casey Host", "Dana Player"], all.Games[0].WantToPlay.Order());
        Assert.Equal(["Dana Player"], all.Games[1].WantToPlay);

        // Narrowed by name; a page past the end gives the last; a page is 24, 25 or 50.
        Assert.Equal(["brass"], (await app.Member.Get("/api/want-to-play?search=BRA").Ok<ClubWantToPlayView>()).Games.Select(g => g.Name));
        Assert.Equal(0, (await app.Member.Get("/api/want-to-play?search=zzzz").Ok<ClubWantToPlayView>()).Total);
        var past = await app.Member.Get("/api/want-to-play?page=99&pageSize=25").Ok<ClubWantToPlayView>();
        Assert.Equal((1, 25, 3), (past.Page, past.PageSize, past.Games.Count));
        await app.Member.Get("/api/want-to-play?pageSize=24").Refused(HttpStatusCode.BadRequest, "page-size");
    }

    [Theory]
    [InlineData("")]
    [InlineData("search=ark")]
    [InlineData("name=nothing-is-called-this")]
    [InlineData("complexity=Not rated&gameTypes=Unclassified")]
    [InlineData("players=4&playTime=long")]
    [Covers("GET", "/api/collection/count")]
    public async Task The_count_is_what_the_collection_says_matches_the_same_filters(string filters)
    {
        await RecordAsync();
        var page = await app.Member.Get($"/api/collection?{filters}").Ok<CollectionPageView>();
        Assert.Equal(page.Matching, (await app.Member.Get($"/api/collection/count?{filters}").Ok<CollectionCountView>()).Matching);
        Assert.Equal(page.Matching, (await app.Member.Get($"/api/collection/count?{filters}").Ok()).GetProperty("matching").GetInt32());
    }

    [Fact]
    [Covers("GET", "/api/collection")]
    [Covers("GET", "/api/collection/count")]
    public async Task The_owners_and_mechanisms_to_filter_by_come_only_when_asked_for_and_each_game_always_says_who_owns_it()
    {
        await RecordAsync();
        await app.Member.Get("/api/collection/count?playTime=forever").Refused(HttpStatusCode.BadRequest, "play-time-invalid");

        var plain = await app.Member.Get("/api/collection?search=ark").Ok();
        Assert.False(plain.TryGetProperty("owners", out _));
        Assert.False(plain.TryGetProperty("mechanisms", out _));
        Assert.Contains("Casey Host", plain.GetProperty("games")[0].GetProperty("interest").GetProperty("owners").EnumerateArray().Select(o => o.GetString()));

        var owners = await app.Member.Get("/api/collection?includeOwners=true").Ok<CollectionPageView>();
        Assert.Contains(app.Casey.Value, owners.Owners!.Select(o => o.Id));
        Assert.Null(owners.Mechanisms);
        var mechanisms = await app.Member.Get("/api/collection?includeMechanisms=true").Ok<CollectionPageView>();
        Assert.NotNull(mechanisms.Mechanisms);
        Assert.Null(mechanisms.Owners);

        var member = ToolApi.For(app.Member);
        var tool = await CollectionTools.GetCollection(member, Ct);
        Assert.Null(tool.Owners);
        Assert.Null(tool.Mechanisms);
        tool = await CollectionTools.GetCollection(member, Ct, includeMechanisms: true, includeOwners: true);
        Assert.NotEmpty(tool.Owners!);
        Assert.NotNull(tool.Mechanisms);
    }

    [Fact]
    [Covers("GET", "/api/me/want-to-play")]
    public async Task My_own_list_has_its_games_only_when_asked_for_and_the_tool_always_asks()
    {
        await RecordAsync();
        var plain = await app.Member.Get("/api/me/want-to-play").Ok();
        Assert.False(plain.TryGetProperty("games", out _));
        Assert.True(plain.TryGetProperty("syncState", out _));

        var asked = await app.Member.Get("/api/me/want-to-play?includeGames=true").Ok<MyWantToPlayView>();
        Assert.Equal(asked.Games, (await CollectionTools.GetMyWantToPlay(ToolApi.For(app.Member), Ct)).Games);
        Assert.NotNull(asked.Games);
    }

    [Fact]
    [Covers("GET", "/api/collection")]
    [Covers("GET", "/api/want-to-play")]
    public async Task Members_and_everyone_with_the_current_club_link_read_both_lists()
    {
        await RecordAsync();
        var frankie = await app.AttendeeAsAsync(app.NameOnly["Frankie"]);
        var (newcomer, _) = await app.NewAccountAsync("not-joined@example.test", "Not Joined");

        foreach (var read in Reads)
        {
            await app.Member.Get(read).Ok();
            await frankie.Get(read).Ok();
            await app.Anonymous.Get($"{read}?link={app.ClubLink}").Ok();
            var (joining, _) = await app.NewAccountAsync($"joining-{Guid.NewGuid():N}@example.test", $"Joining {Guid.NewGuid():N}"[..16]);
            await joining.Get($"{read}?link={app.ClubLink}").Ok();
            await joining.Get(read).Ok();

            await app.Anonymous.Get($"{read}?link=an-old-link").Refused(HttpStatusCode.NotFound, "link-invalid");
            await newcomer.Get(read).Refused(HttpStatusCode.Forbidden, "members-only");
            await app.Anonymous.Get(read).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");

            // Who asks comes first: a member keeps it whatever link they send, and a refusal never says anything of the page asked for.
            await app.Member.Get($"{read}?link=an-old-link").Ok();
            await newcomer.Get($"{read}?link=an-old-link").Refused(HttpStatusCode.NotFound, "link-invalid");
            await newcomer.Get($"{read}?pageSize=7").Refused(HttpStatusCode.Forbidden, "members-only");
        }
    }

    /// <summary>Names, and who owns or wants a game, are for the club: signing in alone shows neither.</summary>
    [Fact]
    [Covers("GET", "/api/me/claim-name")]
    [Covers("POST", "/api/me/claim-name")]
    [Covers("GET", "/api/games/search")]
    public async Task Someone_signed_in_who_has_not_joined_needs_the_current_link_to_claim_a_name_and_cannot_search_games()
    {
        var (newcomer, _) = await app.NewAccountAsync("claims-not-joined@example.test", "Claims Notjoined");
        const string claim = "/api/me/claim-name";

        await newcomer.Get(claim).Refused(HttpStatusCode.Forbidden, "members-only");
        await newcomer.Get($"{claim}?link=an-old-link").Refused(HttpStatusCode.NotFound, "link-invalid");
        await newcomer.Post(claim, new ClaimNameInput(null, true)).Refused(HttpStatusCode.Forbidden, "members-only");
        await newcomer.Post($"{claim}?link=an-old-link", new ClaimNameInput(null, true)).Refused(HttpStatusCode.NotFound, "link-invalid");
        await newcomer.Get("/api/games/search?q=ark").Forbidden();

        var tools = ToolApi.For(newcomer);
        await Assert.ThrowsAsync<McpException>(() => GameKnights.People.Mcp.ClaimTools.ClaimName(tools, Ct));
        Assert.True((await GameKnights.People.Mcp.ClaimTools.ClaimName(tools, Ct, link: app.ClubLink)).Show);
        Assert.False((await newcomer.Post($"{claim}?link={app.ClubLink}", new ClaimNameInput(null, true)).Ok<ClaimStepView>()).Show);
    }

    /// <summary>Someone already signed in only has to open the club link (#190).</summary>
    [Fact]
    [Covers("GET", "/api/game-nights/{id:guid}/host-call")]
    public async Task Someone_signed_in_who_has_not_joined_is_told_how_to_join()
    {
        const string steps = "You're signed in but not a club member yet. To join, open the club link an organiser shared.";
        var (client, _) = await app.NewAccountAsync("steps-not-joined@example.test", "Steps Notjoined");

        foreach (var read in Reads.Append($"/api/game-nights/{app.Night.Value}/host-call"))
        {
            using var refused = await client.Get(read);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Contains(steps, System.Text.RegularExpressions.Regex.Unescape(await refused.Content.ReadAsStringAsync(Ct)), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task An_assistants_tools_read_both_lists_for_a_member()
    {
        await RecordAsync();
        var member = ToolApi.For(app.Member);
        var wanted = await CollectionTools.GetClubWantToPlay(member, Ct);
        Assert.Equal("Zoo Vadis", wanted.Games[0].Name);
        Assert.Equal(["Ark Nova"], (await CollectionTools.GetClubWantToPlay(member, Ct, search: "ark")).Games.Select(g => g.Name));
        Assert.True((await member.GetCollectionAsync(ct: Ct)).Ok);

        var (client, _) = await app.NewAccountAsync("tools-not-joined@example.test", "Tools Notjoined");
        var newcomer = ToolApi.For(client);
        await Assert.ThrowsAsync<McpException>(() => CollectionTools.GetClubWantToPlay(newcomer, Ct));
        Assert.Equal("members-only", (await newcomer.GetCollectionAsync(ct: Ct)).Code);
    }
}

/// <summary>#113: once the club link is reset, the link before it opens neither list, and the new one opens both.</summary>
public sealed class WantToPlayAfterResetApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    public async Task Only_the_current_link_reads_the_lists()
    {
        var before = app.ClubLink;
        var frankie = await app.AttendeeAsAsync(app.NameOnly["Frankie"]);
        await app.Organiser.Post("/api/club-link/reset", new { }).Ok();
        string now;
        using (var scope = app.Services.CreateScope())
        {
            now = await scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IClubLink>().GetTokenAsync(TestContext.Current.CancellationToken);
        }

        Assert.NotEqual(before, now);
        foreach (var read in new[] { "/api/collection", "/api/want-to-play" })
        {
            await app.Anonymous.Get($"{read}?link={before}").Refused(HttpStatusCode.NotFound, "link-invalid");
            await app.Anonymous.Get($"{read}?link={now}").Ok();
            await frankie.Get(read).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
        }
    }
}