using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GameKnights.Tests.Api;

/// <summary>
/// Choose and switch view (#113, User Story 2): a person's own night presentation, else the club's
/// Default view, decides how a Democracy night opens; organisers set the Default view and the view switch on Club
/// settings. A name-only member's view is kept on their person through the club-link cookie, with no new id.
/// </summary>
public sealed class NightPresentationApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Sheet => $"/api/nights/{app.Night.Value}/democracy?includeNightPresentation=true";

    private string OpenLink => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{app.Night.Value}?includeNightPresentation=true";

    private static string View(JsonElement sheet) => sheet.GetProperty("nightPresentation").GetString()!;

    private async Task SetClubAsync(string view, bool showSwitch)
    {
        var defaults = JsonNode.Parse((await app.Organiser.Get("/api/club/defaults").Ok()).GetRawText())!.AsObject();
        defaults["nightPresentation"] = view;
        defaults["offerNightPresentationChoice"] = showSwitch;
        var saved = await app.Organiser.Put("/api/club/defaults", defaults).Ok();
        Assert.Equal(view, saved.GetProperty("nightPresentation").GetString());
        Assert.Equal(showSwitch, saved.GetProperty("offerNightPresentationChoice").GetBoolean());
    }

    [Fact]
    [Covers("PUT", "/api/me/night-presentation")]
    [Covers("GET", "/api/club/defaults")]
    [Covers("PUT", "/api/club/defaults")]
    public async Task The_night_opens_in_your_own_view_else_the_clubs_default()
    {
        try
        {
            await SetClubAsync("guided", showSwitch: false);
            var sheet = await app.Member.Get(Sheet).Ok();
            Assert.Equal("guided", View(sheet));
            Assert.False(sheet.GetProperty("offerNightPresentationChoice").GetBoolean());
            Assert.Equal("guided", (await app.Member.Get(OpenLink).Ok()).GetProperty("nightPresentation").GetString());

            // Dana chooses Sheet view for herself: her nights open in it; nobody else's view changes.
            await app.Member.Put("/api/me/night-presentation", new { nightPresentation = "whole-night" }).NoContent();
            Assert.Equal("whole-night", View(await app.Member.Get(Sheet).Ok()));
            Assert.Equal("whole-night", (await app.Member.Get(OpenLink).Ok()).GetProperty("nightPresentation").GetString());
            Assert.Equal("whole-night", (await app.Member.Get("/api/me/account").Ok()).GetProperty("nightPresentation").GetString());
            Assert.Equal("guided", View(await app.Host.Get(Sheet).Ok()));

            // My account gives the club's beside a person's own, and to someone who has chosen none.
            Assert.Equal("guided", (await app.Member.Get("/api/me/account").Ok()).GetProperty("clubNightPresentation").GetString());
            Assert.Equal("guided", (await app.Host.Get("/api/me/account").Ok()).GetProperty("clubNightPresentation").GetString());
        }
        finally
        {
            await app.Member.Put("/api/me/night-presentation", new { nightPresentation = "guided" }).NoContent();
            await SetClubAsync("whole-night", showSwitch: true);
        }
    }

    [Fact]
    [Covers("PUT", "/api/me/night-presentation")]
    public async Task An_unknown_view_is_refused_and_no_known_person_is_asked_for_a_name()
    {
        await app.Member.Put("/api/me/night-presentation", new { nightPresentation = "Spreadsheet" }).Refused(HttpStatusCode.BadRequest, "presentation-unknown");
        await app.Anonymous.Put("/api/me/night-presentation", new { nightPresentation = "whole-night" }).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
    }

    /// <summary>The check the PUT makes: someone signed in, or the name the club-link cookie remembers; their own choice, else the club's.</summary>
    [Fact]
    [Covers("GET", "/api/me/night-presentation")]
    public async Task How_nights_are_presented_to_me_is_my_own_choice_else_the_clubs_and_nobodys_with_no_name()
    {
        const string mine = "/api/me/night-presentation";
        var browser = await app.AttendeeAsAsync(app.NameOnly.Values.Last());
        try
        {
            await SetClubAsync("guided", showSwitch: true);
            Assert.Equal("guided", View(await browser.Get(mine).Ok()));
            Assert.Equal("guided", View(await app.Host.Get(mine).Ok()));

            await browser.Put(mine, new { nightPresentation = "whole-night" }).NoContent();
            Assert.Equal("whole-night", View(await browser.Get(mine).Ok()));
            Assert.Equal("guided", View(await app.Host.Get(mine).Ok()));

            await app.Anonymous.Get(mine).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
        }
        finally
        {
            await SetClubAsync("whole-night", showSwitch: true);
        }
    }

    /// <summary>An unknown Default view is refused by its own code, whatever it is, and changes nothing; anyone else is refused as ever.</summary>
    [Fact]
    [Covers("PUT", "/api/club/defaults")]
    public async Task An_unknown_Default_view_is_refused_and_nothing_is_saved()
    {
        var before = (await app.Organiser.Get("/api/club/defaults").Ok()).GetRawText();
        foreach (var unknown in new JsonNode[] { "Spreadsheet", "", "WholeNight", 42 })
        {
            var defaults = JsonNode.Parse(before)!.AsObject();
            defaults["venue"] = "Somewhere else";
            defaults["nightPresentation"] = unknown;
            await app.Organiser.Put("/api/club/defaults", defaults).Refused(HttpStatusCode.BadRequest, "presentation-unknown");
            await app.Member.Put("/api/club/defaults", defaults).Refused(HttpStatusCode.Forbidden, "organisers-only");
        }

        Assert.Equal(before, (await app.Organiser.Get("/api/club/defaults").Ok()).GetRawText());

        // The API's description still names the views there are.
        var described = (await app.Organiser.Get("/openapi/v1.json").Ok()).GetProperty("components").GetProperty("schemas").GetProperty("ClubDefaultsView")
            .GetProperty("properties").GetProperty("nightPresentation");
        Assert.True(described.TryGetProperty("enum", out var names), described.GetRawText());
        Assert.Equal(["whole-night", "guided"], names.EnumerateArray().Where(n => n.ValueKind == JsonValueKind.String).Select(n => n.GetString()));
    }

    [Fact]
    [Covers("PUT", "/api/club/defaults")]
    public async Task Only_organisers_save_the_Default_view_and_the_view_switch()
    {
        var defaults = JsonNode.Parse((await app.Organiser.Get("/api/club/defaults").Ok()).GetRawText())!.AsObject();
        defaults["nightPresentation"] = "guided";
        await app.Member.Put("/api/club/defaults", defaults).Refused(HttpStatusCode.Forbidden, "organisers-only");
    }

    [Fact]
    [Covers("PUT", "/api/me/night-presentation")]
    public async Task A_name_only_members_view_is_kept_on_their_person_through_the_club_link_cookie()
    {
        var browser = app.NewClient();
        var frankie = app.NameOnly.Values.First();
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={frankie.Value}")) { }

        try
        {
            // No person id is sent: the cookie says who it is.
            await browser.Put("/api/me/night-presentation", new { nightPresentation = "guided" }).NoContent();
            Assert.Equal("guided", View(await browser.Get(Sheet).Ok()));

            // A browser with no cookie opens the night in the club's Default view.
            Assert.Equal("whole-night", View(await app.NewClient().Get($"{Sheet}&link={Uri.EscapeDataString(app.ClubLink)}").Ok()));
        }
        finally
        {
            await browser.Put("/api/me/night-presentation", new { nightPresentation = "whole-night" }).NoContent();
        }
    }
}
