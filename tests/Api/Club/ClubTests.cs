using System.Net;
using System.Text.Json;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Tests.Api.Club;

/// <summary>
/// A member's own pages over HTTP (contracts/http-api.md, Members; /api/me): who they are, their account, their
/// emails and notification choices, their table and the games they want to play. Each acts as the caller only.
/// </summary>
public sealed class MeTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/me/")]
    [Covers("GET", "/api/me/account")]
    [Covers("PUT", "/api/me/account")]
    public async Task A_member_reads_who_they_are_and_changes_their_account()
    {
        var me = await app.Member.Get("/api/me").Ok<MeView>();
        Assert.Equal(app.Dana.Value, me.Id);
        Assert.Equal("Member", me.Role);
        Assert.False(me.SystemAdmin);
        Assert.True((await app.SystemAdmin.Get("/api/me").Ok<MeView>()).SystemAdmin);

        var account = await app.As(app.Ellis).Get("/api/me/account").Ok<JsonElement>();
        Assert.Equal("Ellis Player", account.GetProperty("name").GetString());
        var saved = await app.As(app.Ellis).Put("/api/me/account", new { name = "Ellis Playwell", bggUsername = "ellis_games" }).Ok<JsonElement>();
        Assert.Equal("Ellis Playwell", saved.GetProperty("name").GetString());
        await app.As(app.Ellis).Put("/api/me/account", new { name = "Ellis", bggUsername = "not a username!" }).Refused(HttpStatusCode.BadRequest, "bgg-username-invalid");
        await app.As(app.Ellis).Put("/api/me/account", new { name = "", bggUsername = (string?)null }).Refused(HttpStatusCode.BadRequest);

        await app.Anonymous.Get("/api/me").Forbidden();
        await app.Anonymous.Get("/api/me/account").Forbidden();
        await app.Anonymous.Put("/api/me/account", new { name = "Nobody" }).Forbidden();
    }

    [Theory]
    [InlineData("/api/me/notifications")]
    [InlineData("/api/me/emails")]
    [InlineData("/api/me/channels")]
    [Covers("GET", "/api/me/notifications")]
    [Covers("PUT", "/api/me/notifications")]
    [Covers("GET", "/api/me/emails")]
    [Covers("PUT", "/api/me/emails")]
    [Covers("GET", "/api/me/channels")]
    [Covers("PUT", "/api/me/channels")]
    public async Task A_member_turns_an_email_off_and_on(string path)
    {
        // #114 SC-004a: the list is today's twelve, in today's order, the phase messages as the strategies declare them.
        var rows = (await app.Member.Get(path).Ok<JsonElement>()).EnumerateArray().ToList();
        Assert.Equal(
            ["NominationsOpen", "VotingOpen", "VotingClosesSoon", "VotingClosesSoon2", "VotingClosesSoon3", "PlaceOnNight", "TablesPublished", "SeatChanged", "NightCancelled", "NightMoved", "RoleChanged", "NameClaimed"],
            rows.Select(s => s.GetProperty("kind").GetString()));
        string? Text(JsonElement row, string name) => row.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        Assert.Equal(
            ["When the Host call opens and hosts can put games forward", "When sign-up and picks open", "Only where voting's close is scheduled", null, null,
             "When you're on the Reserves List and a place comes free.", "Which table you're at, with a link to the tables", "If an organiser moves you after the tables are out", "If a night you're coming to is cancelled",
             "If a night you're coming to moves to another date", "If you become an organiser or step down", "Organisers: when a member says which name on the list is theirs"],
            rows.Select(r => Text(r, "help")));
        Assert.Equal(
            ["When it opens", "When it opens", "When it happens", "When an organiser publishes", "When it happens", "When it happens", "When it happens", "When it happens", "When it happens"],
            rows.Where((_, i) => i is < 2 or > 4).Select(r => Text(r, "when")));
        Assert.All(rows.Skip(2).Take(3), r => Assert.Matches("^(.+ before the close|The club doesn't send this reminder)$", Text(r, "when")!));

        var settings = await app.Member.Get(path).Ok<JsonElement>();
        var first = settings.EnumerateArray().First();
        var kind = first.GetProperty("kind").GetString()!;
        var on = first.GetProperty("on").GetBoolean();

        var changed = await app.Member.Put(path, new { kind, on = !on }).Ok<JsonElement>();
        Assert.Equal(!on, changed.EnumerateArray().Single(s => s.GetProperty("kind").GetString() == kind && (!s.TryGetProperty("channel", out var c) || c.ValueKind == JsonValueKind.Null || c.GetString() == first.GetProperty("channel").GetString())).GetProperty("on").GetBoolean());
        await app.Member.Put(path, new { kind, on }).Ok();
        await app.Member.Put(path, new { kind = "NoSuchEmail", on = true }).Refused(HttpStatusCode.BadRequest);

        await app.Anonymous.Get(path).Forbidden();
        await app.Anonymous.Put(path, new { kind, on }).Forbidden();
    }

    /// <summary>"You have a place" (#113) has its own row: the API and the assistant's tools list it and set each channel.</summary>
    [Fact]
    [Covers("PUT", "/api/me/notifications")]
    public async Task A_member_turns_You_have_a_place_off_and_on_by_email_and_in_the_browser()
    {
        const string kind = "PlaceOnNight";
        async Task<(string? Label, bool On, bool Browser)> RowAsync()
        {
            var row = (await app.Member.Get("/api/me/notifications").Ok()).EnumerateArray().Single(r => r.GetProperty("kind").GetString() == kind);
            return (row.GetProperty("label").GetString(), row.GetProperty("on").GetBoolean(), row.GetProperty("browser").GetBoolean());
        }

        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(("You have a place", true, false), await RowAsync());
        await app.Member.Put("/api/me/notifications", new { kind, on = false }).Ok();
        Assert.Equal(("You have a place", false, false), await RowAsync());

        var api = ToolApi.For(app.Member);
        Assert.Single(await GameKnights.Notifications.Mcp.EmailTools.GetMyEmails(api, ct), r => r.Kind == kind && !r.On);
        await GameKnights.Notifications.Mcp.EmailTools.SetMyBrowserNotification(api, kind, true, ct);
        await GameKnights.Notifications.Mcp.EmailTools.SetMyEmail(api, kind, true, ct);
        Assert.Equal(("You have a place", true, true), await RowAsync());
        await GameKnights.Notifications.Mcp.EmailTools.SetMyBrowserNotification(api, kind, false, ct);
        Assert.Equal(("You have a place", true, false), await RowAsync());
    }

    [Fact]
    [Covers("GET", "/api/me/notifications/browser")]
    [Covers("POST", "/api/me/notifications/browser")]
    [Covers("DELETE", "/api/me/notifications/browser")]
    public async Task A_member_turns_browser_notifications_on_and_off()
    {
        await app.Member.Get("/api/me/notifications/browser").Ok();
        const string endpoint = "https://push.example.test/send/abc123";
        var body = new { endpoint, p256dh = "BNcRdreALRFXTkOOUHK1EtK2wtaz5Ry4YfYCA_0QTpQtUbVlUls0VJXg7A8u-Ts1XbjhazAkj7I99e8QcYP7DkM", auth = "tBHItJI5svbpez7KI4CCXg" };
        await app.Member.Post("/api/me/notifications/browser", body).Ok();
        await app.Member.Delete($"/api/me/notifications/browser?endpoint={Uri.EscapeDataString(endpoint)}").Ok();
        await app.Member.Post("/api/me/notifications/browser", new { endpoint = "not a url", p256dh = "x", auth = "y" }).Refused(HttpStatusCode.BadRequest);

        await app.Anonymous.Get("/api/me/notifications/browser").Forbidden();
        await app.Anonymous.Post("/api/me/notifications/browser", body).Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/me/nights/{id:guid}/table")]
    [Covers("GET", "/api/me/want-to-play")]
    public async Task A_member_reads_their_table_and_the_games_they_want_to_play()
    {
        // Before the tables are published there is no table to show.
        var table = await app.Member.Get($"/api/me/nights/{app.Night.Value}/table").Status();
        Assert.True(table is HttpStatusCode.OK or HttpStatusCode.NotFound, $"{table}");
        await app.Member.Get("/api/me/want-to-play").Ok();
        await app.Anonymous.Get($"/api/me/nights/{app.Night.Value}/table").Forbidden();
        await app.Anonymous.Get("/api/me/want-to-play").Forbidden();
    }
}

/// <summary>
/// The club's records over HTTP: past nights (members and organisers, 403 members-only otherwise), the audit trail
/// and the night's exports (organisers only), stats and the club's collection.
/// </summary>
public sealed class ClubRecordsTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/past-nights/")]
    [Covers("GET", "/api/past-nights/{date}")]
    public async Task Past_nights_are_for_members_and_organisers()
    {
        var past = await app.Member.Get("/api/past-nights").Ok<PastNightsView>();
        Assert.Equal(1, past.Page);
        await app.Member.Get($"/api/past-nights/{DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1):yyyy-MM-dd}").Refused(HttpStatusCode.NotFound);
        await app.Member.Get("/api/past-nights/not-a-date").Refused(HttpStatusCode.NotFound, "night-not-found");
        await app.Anonymous.Get("/api/past-nights").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/audit")]
    public async Task The_audit_trail_is_for_organisers_only()
    {
        var audit = await app.Organiser.Get("/api/audit?pageSize=25").Ok<JsonElement>();
        Assert.True(audit.GetProperty("total").GetInt32() > 0);
        Assert.True(audit.GetProperty("entries").GetArrayLength() <= 25);
        await app.Member.Get("/api/audit").Forbidden("organisers-only");
        await app.Anonymous.Get("/api/audit").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/game-nights/{id:guid}/exports/")]
    [Covers("GET", "/api/game-nights/{id:guid}/exports/registrations.csv")]
    [Covers("GET", "/api/game-nights/{id:guid}/exports/tables.csv")]
    public async Task The_nights_exports_are_for_organisers_only()
    {
        var e = $"/api/game-nights/{app.Night.Value}/exports";
        await app.Organiser.Get(e).Ok();
        using (var csv = await app.Organiser.Get($"{e}/registrations.csv"))
        {
            Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
            Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
            var text = await csv.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("Dana", text, StringComparison.Ordinal);
        }

        // Tables are not published yet.
        var tables = await app.Organiser.Get($"{e}/tables.csv").Status();
        Assert.True(tables is HttpStatusCode.OK or HttpStatusCode.Conflict or HttpStatusCode.NotFound, $"{tables}");

        foreach (var who in new[] { app.Member, app.Anonymous })
        {
            await who.Get(e).Forbidden();
            await who.Get($"{e}/registrations.csv").Forbidden();
            await who.Get($"{e}/tables.csv").Forbidden();
        }
    }

    [Fact]
    [Covers("GET", "/api/stats/club")]
    [Covers("GET", "/api/stats/me")]
    [Covers("GET", "/api/stats/my-collection")]
    public async Task Stats_are_for_members()
    {
        await app.Member.Get("/api/stats/club").Ok();
        await app.Member.Get("/api/stats/me").Ok();
        await app.Member.Get("/api/stats/my-collection").Ok();
        await app.Anonymous.Get("/api/stats/club").Forbidden();
        await app.Anonymous.Get("/api/stats/me").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/collection")]
    [Covers("GET", "/api/games/search")]
    [Covers("GET", "/api/n/{link}/games/search")]
    public async Task Members_search_games_and_the_clubs_collection()
    {
        await app.Member.Get("/api/collection").Ok();
        var hits = await app.Member.Get("/api/games/search?q=Catan").Ok<JsonElement>();
        Assert.Contains("CATAN", hits.GetRawText(), StringComparison.OrdinalIgnoreCase);
        await app.Member.Get("/api/games/search?q=C").Refused(HttpStatusCode.BadRequest, "query-too-short");
        var linkHits = await app.Anonymous.Get($"/api/n/{app.ClubLink}/games/search?q=Pandemic").Ok<JsonElement>();
        Assert.Contains("Pandemic", linkHits.GetRawText(), StringComparison.Ordinal);
        await app.Anonymous.Get("/api/n/not-the-link/games/search?q=Pandemic").Refused(HttpStatusCode.NotFound, "link-invalid");
        await app.Anonymous.Get("/api/games/search?q=Catan").Forbidden();
    }
}

/// <summary>
/// Settings over HTTP (contracts/http-api.md, Settings and System admin): club defaults (organisers), email setup,
/// backups and the club export (system admins; 403 otherwise).
/// </summary>
public sealed class SettingsTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/club/defaults")]
    [Covers("PUT", "/api/club/defaults")]
    public async Task An_organiser_reads_and_saves_the_club_defaults()
    {
        var defaults = await app.Organiser.Get("/api/club/defaults").Ok<JsonElement>();
        await app.Organiser.Put("/api/club/defaults", defaults).Ok();
        await app.Member.Get("/api/club/defaults").Forbidden();
        await app.Anonymous.Get("/api/club/defaults").Forbidden();
        await app.Member.Put("/api/club/defaults", defaults).Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/club/email/")]
    public async Task Email_setup_is_for_system_admins()
    {
        await app.SystemAdmin.Get("/api/club/email").Ok();
        await app.PlainOrganiser.Get("/api/club/email").Forbidden();
        await app.Member.Get("/api/club/email").Forbidden();
        await app.Anonymous.Get("/api/club/email").Forbidden();
        await app.Member.Put("/api/club/email", new { }).Forbidden();
        await app.Member.Post("/api/club/email/test").Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/admin/backups/")]
    [Covers("POST", "/api/admin/backups/")]
    [Covers("GET", "/api/admin/backups/schedule")]
    [Covers("PUT", "/api/admin/backups/schedule")]
    public async Task A_system_admin_takes_a_backup_and_sets_the_schedule()
    {
        await app.SystemAdmin.Post("/api/admin/backups").Ok();
        var list = await app.SystemAdmin.Get("/api/admin/backups").Ok<JsonElement>();
        Assert.Contains("\"id\"", list.GetRawText(), StringComparison.OrdinalIgnoreCase);

        var schedule = await app.SystemAdmin.Get("/api/admin/backups/schedule").Ok<JsonElement>();
        // The default (T264): weekly on Tuesday at 03:00 in the club's time zone, kept 30 days.
        Assert.Equal(("Weekly", "Tuesday", "03:00:00", 30), (schedule.GetProperty("frequency").GetString(), ((DayOfWeek)schedule.GetProperty("day").GetInt32()).ToString(),
            schedule.GetProperty("localTime").GetString(), schedule.GetProperty("keepDays").GetInt32()));
        var daily = await app.SystemAdmin.Put("/api/admin/backups/schedule", new { frequency = "Daily", day = (int)DayOfWeek.Sunday, keepDays = 14, localTime = "02:15", timeZone = "Europe/London" }).Ok<JsonElement>();
        Assert.Equal(("Daily", "02:15:00", "Europe/London"), (daily.GetProperty("frequency").GetString(), daily.GetProperty("localTime").GetString(), daily.GetProperty("timeZone").GetString()));
        await app.SystemAdmin.Put("/api/admin/backups/schedule", new { frequency = "Daily", day = 0, keepDays = 14, timeZone = "Mars/Olympus" }).Refused(HttpStatusCode.BadRequest, "backup-time-zone");
        await app.SystemAdmin.Put("/api/admin/backups/schedule", new { frequency = "Weekly", day = 0, keepDays = 0 }).Refused(HttpStatusCode.BadRequest, "backup-keep-days");

        foreach (var who in new[] { app.PlainOrganiser, app.Member, app.Anonymous })
        {
            await who.Get("/api/admin/backups").Forbidden();
            await who.Post("/api/admin/backups").Forbidden();
            await who.Get("/api/admin/backups/schedule").Forbidden();
            await who.Post("/api/admin/backups/some-backup/restore", new { clubName = "Sample Board Game Club" }).Forbidden();
        }
    }

    [Fact]
    [Covers("GET", "/api/admin/export/")]
    [Covers("GET", "/api/admin/export/club.json")]
    [Covers("GET", "/api/import/last")]
    public async Task A_system_admin_exports_the_club()
    {
        var summary = await app.SystemAdmin.Get("/api/admin/export").Ok();
        using (var file = await app.SystemAdmin.Get("/api/admin/export/club.json"))
        {
            Assert.Equal(HttpStatusCode.OK, file.StatusCode);
            var json = await file.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("Sample Board Game Club", json, StringComparison.Ordinal);

            // The summary is counted without building the file, and says what the file holds.
            var root = JsonDocument.Parse(json).RootElement;
            int Held(string part) => root.TryGetProperty(part, out var list) ? list.GetArrayLength() : 0;
            int Said(string count) => summary.GetProperty(count).GetInt32();
            Assert.Equal((Held("members"), Held("history") + Held("oneOffs"), Held("series"), Held("games")),
                (Said("people"), Said("nights"), Said("series"), Said("games")));
            Assert.True(Said("people") > 0 && Said("nights") > 0 && Said("games") > 0);
        }

        var last = await app.SystemAdmin.Get("/api/import/last").Status();
        Assert.True(last is HttpStatusCode.OK or HttpStatusCode.NotFound, $"{last}");

        foreach (var who in new[] { app.PlainOrganiser, app.Member, app.Anonymous })
        {
            await who.Get("/api/admin/export").Forbidden();
            await who.Get("/api/admin/export/club.json").Forbidden();
            await who.Post("/api/import", new { }).Forbidden();
        }
    }
}

/// <summary>The club's time zone (T206, FR-036): no built-in value; an organiser sets it with the club's defaults.</summary>
public sealed class ClubTimeZoneTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("PUT", "/api/club/defaults")]
    public async Task An_organiser_sets_the_clubs_time_zone_and_an_unknown_one_is_refused()
    {
        var defaults = await app.Organiser.Get("/api/club/defaults").Ok<GameKnights.Membership.Contracts.ClubDefaultsView>();
        Assert.Equal("Europe/London", defaults.TimeZone); // the sample club sets its own

        var dublin = await app.Organiser.Put("/api/club/defaults", defaults with { TimeZone = "Europe/Dublin" }).Ok<GameKnights.Membership.Contracts.ClubDefaultsView>();
        Assert.Equal("Europe/Dublin", dublin.TimeZone);

        // Left out, it stays; a name that isn't a time zone is refused.
        var kept = await app.Organiser.Put("/api/club/defaults", dublin with { TimeZone = null }).Ok<GameKnights.Membership.Contracts.ClubDefaultsView>();
        Assert.Equal("Europe/Dublin", kept.TimeZone);
        await app.Organiser.Put("/api/club/defaults", dublin with { TimeZone = "Middle/Earth" }).Refused(HttpStatusCode.BadRequest, "time-zone");
    }
}
