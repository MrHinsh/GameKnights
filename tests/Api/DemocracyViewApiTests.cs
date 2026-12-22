using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GameKnights.Tests.Api;

/// <summary>
/// Choose and switch view (#113, User Story 2; contracts/api.md): a person's own Democracy view, else the club's
/// Default view, decides how a Democracy night opens; organisers set the Default view and the view switch on Club
/// settings. A name-only member's view is kept on their person through the club-link cookie, with no new id.
/// </summary>
public sealed class DemocracyViewApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Sheet => $"/api/nights/{app.Night.Value}/sheet";

    private string OpenLink => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{app.Night.Value}";

    private static string View(JsonElement sheet) => sheet.GetProperty("viewSettings").GetProperty("effectiveView").GetString()!;

    private async Task SetClubAsync(string view, bool showSwitch)
    {
        var defaults = JsonNode.Parse((await app.Organiser.Get("/api/club/defaults").Ok()).GetRawText())!.AsObject();
        defaults["democracyDefaultView"] = view;
        defaults["showViewSwitch"] = showSwitch;
        var saved = await app.Organiser.Put("/api/club/defaults", defaults).Ok();
        Assert.Equal(view, saved.GetProperty("democracyDefaultView").GetString());
        Assert.Equal(showSwitch, saved.GetProperty("showViewSwitch").GetBoolean());
    }

    [Fact]
    [Covers("PUT", "/api/me/democracy-view")]
    [Covers("GET", "/api/club/defaults")]
    [Covers("PUT", "/api/club/defaults")]
    public async Task The_night_opens_in_your_own_view_else_the_clubs_default()
    {
        try
        {
            await SetClubAsync("NightPage", showSwitch: false);
            var sheet = await app.Member.Get(Sheet).Ok();
            Assert.Equal("NightPage", View(sheet));
            Assert.False(sheet.GetProperty("viewSettings").GetProperty("showViewSwitch").GetBoolean());
            Assert.Equal("NightPage", (await app.Member.Get(OpenLink).Ok()).GetProperty("effectiveView").GetString());

            // Dana chooses Sheet view for herself: her nights open in it; nobody else's view changes.
            await app.Member.Put("/api/me/democracy-view", new { view = "SheetView" }).NoContent();
            Assert.Equal("SheetView", View(await app.Member.Get(Sheet).Ok()));
            Assert.Equal("SheetView", (await app.Member.Get(OpenLink).Ok()).GetProperty("effectiveView").GetString());
            Assert.Equal("SheetView", (await app.Member.Get("/api/me/account").Ok()).GetProperty("democracyView").GetString());
            Assert.Equal("NightPage", View(await app.Host.Get(Sheet).Ok()));
        }
        finally
        {
            await app.Member.Put("/api/me/democracy-view", new { view = "NightPage" }).NoContent();
            await SetClubAsync("SheetView", showSwitch: true);
        }
    }

    [Fact]
    [Covers("PUT", "/api/me/democracy-view")]
    public async Task An_unknown_view_is_refused_and_no_known_person_is_asked_for_a_name()
    {
        await app.Member.Put("/api/me/democracy-view", new { view = "Spreadsheet" }).Refused(HttpStatusCode.BadRequest, "view-invalid");
        await app.Anonymous.Put("/api/me/democracy-view", new { view = "SheetView" }).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
    }

    [Fact]
    [Covers("PUT", "/api/club/defaults")]
    public async Task Only_organisers_save_the_Default_view_and_the_view_switch()
    {
        var defaults = JsonNode.Parse((await app.Organiser.Get("/api/club/defaults").Ok()).GetRawText())!.AsObject();
        defaults["democracyDefaultView"] = "NightPage";
        await app.Member.Put("/api/club/defaults", defaults).Refused(HttpStatusCode.Forbidden, "organisers-only");
    }

    [Fact]
    [Covers("PUT", "/api/me/democracy-view")]
    public async Task A_name_only_members_view_is_kept_on_their_person_through_the_club_link_cookie()
    {
        var browser = app.NewClient();
        var frankie = app.NameOnly.Values.First();
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={frankie.Value}")) { }

        try
        {
            // No person id is sent: the cookie says who it is.
            await browser.Put("/api/me/democracy-view", new { view = "NightPage" }).NoContent();
            Assert.Equal("NightPage", View(await browser.Get(Sheet).Ok()));

            // A browser with no cookie opens the night in the club's Default view.
            Assert.Equal("SheetView", View(await app.NewClient().Get($"{Sheet}?link={Uri.EscapeDataString(app.ClubLink)}").Ok()));
        }
        finally
        {
            await browser.Put("/api/me/democracy-view", new { view = "SheetView" }).NoContent();
        }
    }
}
