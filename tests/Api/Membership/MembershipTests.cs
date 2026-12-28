using System.Net;
using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.Membership.Contracts;

namespace GameKnights.Tests.Api.Membership;

/// <summary>
/// Members over HTTP (contracts/http-api.md, Organisers: members, club link, roles; FR-001 to FR-004, FR-042): the
/// members list, the club link and its reset, name-only members, merging, making an organiser and stepping down.
/// </summary>
public sealed class MembersTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/members")]
    public async Task Organisers_see_the_members_and_nobody_else_does()
    {
        var members = await app.Organiser.Get("/api/members").Ok<MembersView>();
        Assert.Contains(members.Accounts, m => m.Id == app.Dana.Value && m.HasAccount && m.Role == "Member");
        Assert.Contains(members.Accounts, m => m.Id == app.Blair.Value && m.Role == "Organiser");
        Assert.All(app.NameOnly.Values, id => Assert.Contains(members.NameOnly, m => m.Id == id.Value && !m.HasAccount));
        Assert.StartsWith("/n/", members.ClubLink, StringComparison.Ordinal);

        await app.Member.Get("/api/members").Forbidden("organisers-only");
        await app.Anonymous.Get("/api/members").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/club-link")]
    [Covers("GET", "/api/me/club-link")]
    [Covers("POST", "/api/club-link/reset")]
    public async Task The_club_link_is_read_by_members_and_reset_by_organisers()
    {
        var link = await app.Organiser.Get("/api/club-link").Ok<ClubLinkView>();
        Assert.StartsWith("/n/", link.Link, StringComparison.Ordinal);
        var mine = await app.Member.Get("/api/me/club-link").Ok<ClubLinkView>();
        Assert.StartsWith("/n/", mine.Link, StringComparison.Ordinal);

        await app.Member.Get("/api/club-link").Forbidden();
        await app.Anonymous.Get("/api/me/club-link").Forbidden();
        await app.Member.Post("/api/club-link/reset").Forbidden();
        await app.Anonymous.Post("/api/club-link/reset").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/me/club")]
    public async Task The_page_frame_gives_each_caller_the_club_as_they_see_it()
    {
        var look = await app.Anonymous.Get("/api/club/look").Ok<ClubLookView>();
        var name = (await app.Member.Get("/api/me/account").Ok<MyAccountView>()).Name;
        var mine = await app.Member.Get("/api/me/club").Ok<MyClubView>();
        Assert.Equal((look.ClubName, look.Theme, name), (mine.ClubName, mine.Theme, mine.Name));
        // The link is written differently each time it is given, so what counts is that it opens the club's nights.
        Assert.StartsWith("/n/", mine.ClubLink, StringComparison.Ordinal);
        await app.Anonymous.Get($"/api{mine.ClubLink}/nights").Ok<AttendeeNightsView>();

        // Someone not signed in gets the club's name and look, and nothing else is in the answer.
        var visitor = await app.Anonymous.Get("/api/me/club").Ok();
        Assert.Equal(["clubName", "theme"], visitor.EnumerateObject().Select(p => p.Name));

        // Someone who signed in but has not joined has a name and no club link.
        var (newcomer, _) = await app.NewAccountAsync("frame-not-joined@example.test", "Not Joined Yet");
        var theirs = await newcomer.Get("/api/me/club").Ok();
        Assert.Equal(["clubName", "theme", "name"], theirs.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    [Covers("POST", "/api/people/name-only")]
    public async Task An_organiser_adds_a_name_only_member()
    {
        var added = await app.Organiser.Post("/api/people/name-only", new { name = "Lou" }).Ok<MembersView>();
        Assert.Contains(added.NameOnly, m => m.Name == "Lou" && !m.HasAccount);
        await app.Organiser.Post("/api/people/name-only", new { name = "Lou" }).Refused(HttpStatusCode.Conflict, "name-taken");
        await app.Organiser.Post("/api/people/name-only", new { name = new string('x', 41) }).Refused(HttpStatusCode.BadRequest, "name-too-long");
        await app.Member.Post("/api/people/name-only", new { name = "Max" }).Forbidden();
        await app.Anonymous.Post("/api/people/name-only", new { name = "Max" }).Forbidden();
    }

    [Fact]
    [Covers("POST", "/api/members/{id:guid}/make-organiser")]
    [Covers("POST", "/api/members/{id:guid}/step-down")]
    public async Task An_organiser_makes_a_member_an_organiser_who_then_steps_down()
    {
        var made = await app.Organiser.Post($"/api/members/{app.Ellis.Value}/make-organiser").Ok<MembersView>();
        Assert.Equal("Organiser", made.Accounts.Single(m => m.Id == app.Ellis.Value).Role);
        await app.Organiser.Post($"/api/members/{app.NameOnly["Frankie"].Value}/make-organiser").Refused(HttpStatusCode.BadRequest, "organiser-needs-account");

        var down = await app.Organiser.Post($"/api/members/{app.Ellis.Value}/step-down").Ok<MembersView>();
        Assert.Equal("Member", down.Accounts.Single(m => m.Id == app.Ellis.Value).Role);

        await app.Member.Post($"/api/members/{app.Dana.Value}/make-organiser").Forbidden();
        await app.Member.Post($"/api/members/{app.Blair.Value}/step-down").Forbidden();
        await app.Anonymous.Post($"/api/members/{app.Dana.Value}/make-organiser").Forbidden();
    }

}

/// <summary>Resetting the club link (FR-002): the old one stops working at once. On its own club, as it changes the link.</summary>
public sealed class ClubLinkResetTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    public async Task Resetting_the_club_link_retires_the_old_one()
    {
        var before = app.ClubLink;
        var reset = await app.Organiser.Post("/api/club-link/reset").Ok<ClubLinkView>();
        Assert.DoesNotContain(before, reset.Link, StringComparison.Ordinal);
        await app.Anonymous.Get($"/api/n/{before}/nights").Refused(HttpStatusCode.NotFound, "link-invalid");
    }
}

/// <summary>Merging people and claiming a name (FR-001c, FR-004a): a new account takes over a name-only member's history.</summary>
public sealed class MergeAndClaimTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("POST", "/api/people/{id:guid}/merge")]
    public async Task An_organiser_merges_a_name_only_member_into_an_account()
    {
        var (_, kim) = await app.NewAccountAsync("kim@example.test", "Kim Newcomer");
        var frankie = app.NameOnly["Frankie"].Value;
        await app.Member.Post($"/api/people/{frankie}/merge", new { accountId = kim }).Forbidden();

        var merged = await app.Organiser.Post($"/api/people/{frankie}/merge", new { accountId = kim }).Ok<MembersView>();
        Assert.DoesNotContain(merged.NameOnly, m => m.Id == frankie);
        await app.Organiser.Post($"/api/people/{frankie}/merge", new { accountId = kim }).Refused(HttpStatusCode.Conflict, "already-merged");
    }

    [Fact]
    [Covers("GET", "/api/me/claim-name")]
    [Covers("POST", "/api/me/claim-name")]
    [Covers("GET", "/api/members/claims")]
    [Covers("POST", "/api/members/{id:guid}/undo-merge")]
    [Covers("DELETE", "/api/members/{id:guid}/claim-notice")]
    public async Task A_new_member_claims_their_name_and_an_organiser_undoes_it_or_dismisses_it()
    {
        var (sam, samId) = await app.NewAccountAsync("sam@example.test", "Sam Newcomer");
        await sam.Get($"/join/{app.ClubLink}");
        var step = await sam.Get("/api/me/claim-name?q=Ha").Ok<ClaimStepView>();
        Assert.True(step.Show);
        var harper = Assert.Single(step.Names, n => n.Name == "Harper");

        await sam.Post("/api/me/claim-name", new ClaimNameInput(harper.Id)).Ok();
        var notices = await app.Organiser.Get("/api/members/claims").Ok<List<ClaimNoticeView>>();
        var notice = Assert.Single(notices, n => n.AccountId == samId);
        Assert.Equal("Harper", notice.Name);
        await app.Member.Get("/api/members/claims").Forbidden();

        // Undo: Harper is a name-only member again.
        await app.Member.Post($"/api/members/{samId}/undo-merge").Forbidden();
        await app.Organiser.Post($"/api/members/{samId}/undo-merge").Ok<List<ClaimNoticeView>>();
        var undone = await app.Organiser.Get("/api/members").Ok<MembersView>();
        Assert.True(undone.NameOnly.Any(m => m.Name == "Harper"), System.Text.Json.JsonSerializer.Serialize(undone));

        // A second newcomer claims a name and the organiser keeps it, dismissing the notice.
        var (ari, ariId) = await app.NewAccountAsync("ari@example.test", "Ari Newcomer");
        await ari.Get($"/join/{app.ClubLink}");
        var indy = (await ari.Get("/api/me/claim-name?q=In").Ok<ClaimStepView>()).Names.Single(n => n.Name == "Indy");
        await ari.Post("/api/me/claim-name", new ClaimNameInput(indy.Id)).Ok();
        await app.Member.Delete($"/api/members/{ariId}/claim-notice").Forbidden();
        await app.Organiser.Delete($"/api/members/{ariId}/claim-notice").Ok();
        Assert.DoesNotContain(await app.Organiser.Get("/api/members/claims").Ok<List<ClaimNoticeView>>(), n => n.AccountId == ariId);

        // A member whose account is already linked does not see the step (FR-001c).
        Assert.False((await ari.Get("/api/me/claim-name").Ok<ClaimStepView>()).Show);
        await app.Anonymous.Get("/api/me/claim-name").Forbidden();
    }
}

/// <summary>System admins (T227, FR-054a): only a system admin lists, adds and removes them; the last one stays.</summary>
public sealed class SystemAdminTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/admin/system-admins/")]
    [Covers("PUT", "/api/admin/system-admins/{personId:guid}")]
    [Covers("DELETE", "/api/admin/system-admins/{personId:guid}")]
    public async Task A_system_admin_adds_and_removes_another()
    {
        var list = await app.SystemAdmin.Get("/api/admin/system-admins").Ok<SystemAdminsView>();
        var alex = Assert.Single(list.Admins);
        Assert.True(alex.You);
        Assert.Equal("alex@example.test", alex.Email);

        await app.SystemAdmin.Delete($"/api/admin/system-admins/{app.Alex.Value}").Refused(HttpStatusCode.Conflict, "system-admins-last");
        var added = await app.SystemAdmin.Put($"/api/admin/system-admins/{app.Blair.Value}").Ok<SystemAdminsView>();
        Assert.Equal(2, added.Admins.Count);
        await app.SystemAdmin.Put($"/api/admin/system-admins/{app.NameOnly["Gus"].Value}").Refused(HttpStatusCode.BadRequest, "system-admin-needs-account");
        var removed = await app.SystemAdmin.Delete($"/api/admin/system-admins/{app.Blair.Value}").Ok<SystemAdminsView>();
        Assert.Single(removed.Admins);

        // An organiser who is not a system admin, a member and anyone else are refused, and see no emails.
        foreach (var who in new[] { app.PlainOrganiser, app.Member, app.Anonymous })
        {
            await who.Get("/api/admin/system-admins").Forbidden();
            await who.Put($"/api/admin/system-admins/{app.Dana.Value}").Forbidden();
            await who.Delete($"/api/admin/system-admins/{app.Alex.Value}").Forbidden();
        }
    }
}

/// <summary>The club's look and welcome page (FR-001e, T192): public reads, system admin or organiser changes.</summary>
public sealed class ClubLookTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/club/look")]
    [Covers("GET", "/api/club/themes")]
    [Covers("PUT", "/api/club/theme")]
    public async Task The_club_theme_is_read_by_anyone_and_changed_by_a_system_admin()
    {
        var look = await app.Anonymous.Get("/api/club/look").Ok<ClubLookView>();
        Assert.Equal("Sample Board Game Club", look.ClubName);

        var themes = await app.SystemAdmin.Get("/api/club/themes").Ok<JsonElement>();
        Assert.Equal(look.Theme, themes.GetProperty("current").GetString());
        var other = themes.GetProperty("themes").EnumerateArray().Select(t => t.GetProperty("theme").GetString()!).First(t => t != look.Theme);
        var changed = await app.SystemAdmin.Put("/api/club/theme", new { theme = other }).Ok<ClubLookView>();
        Assert.Equal(other, changed.Theme);
        await app.SystemAdmin.Put("/api/club/theme", new { theme = "no-such-theme" }).Refused(HttpStatusCode.BadRequest);

        await app.PlainOrganiser.Put("/api/club/theme", new { theme = look.Theme }).Forbidden();
        await app.Member.Put("/api/club/theme", new { theme = look.Theme }).Forbidden();
        await app.Anonymous.Put("/api/club/theme", new { theme = look.Theme }).Forbidden();
        await app.Member.Get("/api/club/themes").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/club/welcome")]
    [Covers("PUT", "/api/club/welcome")]
    public async Task The_welcome_page_is_public_and_changed_by_organisers()
    {
        var welcome = await app.Anonymous.Get("/api/club/welcome").Ok<WelcomeView>();
        Assert.Equal("Sample Board Game Club", welcome.ClubName);

        // The current night's date is given only when asked for, read or saved, and is all a visitor sees of the nights.
        var night = (await app.Member.Get("/api/game-nights/current").Ok<GameKnights.Api.Client.Screens.CurrentNightView>()).Date;
        Assert.False((await app.Anonymous.Get("/api/club/welcome").Ok()).TryGetProperty("currentNightDate", out _));
        Assert.Equal(night, (await app.Anonymous.Get("/api/club/welcome?includeCurrentNight=true").Ok<WelcomeView>()).CurrentNightDate);
        var kept = new WelcomeContentInput("## Hello", []);
        Assert.False((await app.Organiser.Put("/api/club/welcome", kept).Ok()).TryGetProperty("currentNightDate", out _));
        Assert.Equal(night, (await app.Organiser.Put("/api/club/welcome?includeCurrentNight=true", kept).Ok<WelcomeView>()).CurrentNightDate);

        var changed = await app.Organiser.Put("/api/club/welcome", new WelcomeContentInput("## Come and play", [new("Our rules", "https://example.test/rules")], "Free", null)).Ok<WelcomeView>();
        Assert.Equal("## Come and play", changed.Markdown);
        Assert.Equal("Free", changed.Cost);
        Assert.Equal("## Come and play", (await app.Anonymous.Get("/api/club/welcome").Ok<WelcomeView>()).Markdown);

        await app.Member.Put("/api/club/welcome", new WelcomeContentInput("Mine", [])).Forbidden();
        await app.Anonymous.Put("/api/club/welcome", new WelcomeContentInput("Mine", [])).Forbidden();
    }
}
