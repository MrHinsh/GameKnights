using System.Net;
using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>
/// Scheduling over HTTP (contracts/http-api.md, Scheduling; FR-008 to FR-011): series, skipped dates, one-off nights,
/// cancel and move. Organisers only.
/// </summary>
public sealed class SchedulingTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static DateOnly NextWeekday(DayOfWeek day, int weeksAhead)
    {
        var d = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7 * weeksAhead);
        while (d.DayOfWeek != day)
        {
            d = d.AddDays(1);
        }

        return d;
    }

    private static object Series(string name, DateOnly first) => new
    {
        name, weekday = (int)DayOfWeek.Thursday, everyWeeks = 2, startTime = "18:30", closingTime = "22:30",
        venue = "The Back Room, 3 Mill Road", capacity = 20, firstNight = first, lastNight = (DateOnly?)null, phaseSchedule = (object?)null,
    };

    [Fact]
    [Covers("GET", "/api/series")]
    [Covers("POST", "/api/series")]
    [Covers("PUT", "/api/series/{id:guid}")]
    [Covers("POST", "/api/series/{id:guid}/skipped")]
    [Covers("DELETE", "/api/series/{id:guid}/skipped/{date}")]
    [Covers("POST", "/api/series/{id:guid}/end")]
    [Covers("GET", "/api/series/{id:guid}/policies")]
    [Covers("PUT", "/api/series/{id:guid}/policies")]
    public async Task An_organiser_runs_a_series_from_start_to_end()
    {
        var first = NextWeekday(DayOfWeek.Thursday, 3);
        var created = await app.Organiser.Post("/api/series", Series("Thursday Strategy", first)).Ok<GameNightSeriesDto>();
        Assert.Equal("Thursday Strategy", created.Name);
        Assert.Equal(DayOfWeek.Thursday, created.Weekday);
        Assert.Equal(2, created.EveryWeeks);
        Assert.False(created.Ended);

        var listed = await app.Organiser.Get("/api/series").Ok<List<GameNightSeriesDto>>();
        Assert.Contains(listed, s => s.Id == created.Id);

        var edited = await app.Organiser.Put($"/api/series/{created.Id}", Series("Thursday Heavy Games", first)).Ok<GameNightSeriesDto>();
        Assert.Equal("Thursday Heavy Games", edited.Name);
        await app.Organiser.Put($"/api/series/{Guid.NewGuid()}", Series("Nobody's", first)).Refused(HttpStatusCode.NotFound, "series-not-found");
        await app.Organiser.Post("/api/series", Series("", first)).Refused(HttpStatusCode.BadRequest);

        // Skip a date (with why), then put it back; a date that is not the series' is refused.
        var skipped = await app.Organiser.Post($"/api/series/{created.Id}/skipped", new { date = first, reason = "Hall booked" }).Ok<GameNightSeriesDto>();
        Assert.Contains(first, skipped.SkippedDates);
        Assert.Equal("Hall booked", skipped.Skips!.Single(s => s.Date == first).Reason);
        // Night control lists the skipped date, and the audit trail names the series.
        Assert.Contains("Thursday Heavy Games · Skipped", (await app.Organiser.Get("/api/night-control").Ok<NightControlView>()).Nights.Where(n => n.Date == first).Select(n => n.Label));
        Assert.Contains((await app.Organiser.Get("/api/audit").Ok<AuditView>()).Entries, r => r.Subject.Contains("Series: Thursday Heavy Games", StringComparison.Ordinal));
        await app.Organiser.Post($"/api/series/{created.Id}/skipped", new { date = first.AddDays(1) }).Refused(HttpStatusCode.BadRequest, "not-a-series-date");
        var unskipped = await app.Organiser.Delete($"/api/series/{created.Id}/skipped/{first:yyyy-MM-dd}").Ok<GameNightSeriesDto>();
        Assert.DoesNotContain(first, unskipped.SkippedDates);

        // A series' own policies (T222), inheriting the club's until changed.
        var policies = await app.Organiser.Get($"/api/series/{created.Id}/policies").Ok<PlacementRulesView>();
        Assert.Equal("series", policies.Scope);
        Assert.Equal(created.Id, policies.ScopeId);
        Assert.Equal(("Thursday Heavy Games", null), (policies.SeriesName, policies.NightDate));
        var keepApart = await app.Organiser.Put($"/api/series/{created.Id}/policies", new PlacementRulesInput([new("KeepApart", true)])).Ok<PlacementRulesView>();
        Assert.True(keepApart.Rules.Single(r => r.Name == "KeepApart").On);

        var ended = await app.Organiser.Post($"/api/series/{created.Id}/end").Ok<GameNightSeriesDto>();
        Assert.True(ended.Ended);
    }

    [Fact]
    public async Task Only_organisers_schedule()
    {
        var first = NextWeekday(DayOfWeek.Thursday, 3);
        foreach (var who in new[] { app.Member, app.Host, app.Anonymous })
        {
            await who.Get("/api/series").Forbidden();
            await who.Post("/api/series", Series("Sneaky", first)).Forbidden();
            await who.Post("/api/game-nights", new { date = first, startTime = "19:00" }).Forbidden();
            await who.Post($"/api/game-nights/{app.NextNight.Value}/cancel").Forbidden();
            await who.Post($"/api/game-nights/{app.NextNight.Value}/move", new { date = first }).Forbidden();
            await who.Get($"/api/series/{Guid.NewGuid()}/policies").Forbidden();
        }
    }

    [Fact]
    [Covers("POST", "/api/game-nights")]
    [Covers("POST", "/api/game-nights/{id:guid}/move")]
    [Covers("POST", "/api/game-nights/{id:guid}/cancel")]
    public async Task An_organiser_adds_a_one_off_night_moves_it_and_cancels_it()
    {
        var date = NextWeekday(DayOfWeek.Saturday, 5);
        var night = await app.Organiser.Post("/api/game-nights", new { date, startTime = "14:00", name = "Saturday Special" }).Ok<JsonElement>();
        var id = night.GetProperty("id").GetRawText().Trim('"');
        id = night.GetProperty("id").ValueKind == JsonValueKind.Object ? night.GetProperty("id").GetProperty("value").GetString()! : id;
        Assert.Equal(date.ToString("yyyy-MM-dd"), night.GetProperty("date").GetString());

        await app.Organiser.Post("/api/game-nights", new { date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3), startTime = "14:00" })
            .Refused(HttpStatusCode.BadRequest, "date-in-past");
        await app.Organiser.Post("/api/game-nights", new { date, startTime = (string?)null }).Refused(HttpStatusCode.BadRequest, "start-time-required");
        await app.Organiser.Post("/api/game-nights", new { date, startTime = "14:00", capacity = -1 }).Refused(HttpStatusCode.BadRequest, "night-invalid");

        var moved = await app.Organiser.Post($"/api/game-nights/{id}/move", new { date = date.AddDays(1) }).Ok<JsonElement>();
        Assert.Equal(date.AddDays(1).ToString("yyyy-MM-dd"), moved.GetProperty("date").GetString());
        await app.Organiser.Post($"/api/game-nights/{Guid.NewGuid()}/move", new { date }).Refused(HttpStatusCode.NotFound, "night-not-found");

        var cancelled = await app.Organiser.Post($"/api/game-nights/{id}/cancel").Ok();
        await app.Organiser.Post($"/api/game-nights/{Guid.NewGuid()}/cancel").Refused(HttpStatusCode.NotFound, "night-not-found");
        GiveNoCount(night, moved, cancelled);
    }

    [Fact]
    [Covers("PUT", "/api/game-nights/{id:guid}/settings")]
    public async Task An_organiser_changes_an_open_nights_venue_closing_time_and_limits()
    {
        var date = NextWeekday(DayOfWeek.Sunday, 6);
        var night = await app.Organiser.Post("/api/game-nights", new { date, startTime = "13:00", name = "Sunday Session" }).Ok<JsonElement>();
        var id = night.GetProperty("id").ValueKind == JsonValueKind.Object ? night.GetProperty("id").GetProperty("value").GetString()! : night.GetProperty("id").GetString()!;
        var s = $"/api/game-nights/{id}/settings";

        // M50 (change_night): what is given changes, what is left out stays; 0 clears a limit.
        var changed = await app.Organiser.Put(s, new { venue = "The Back Room", closingTime = "18:30", capacity = 12, tables = 3 }).Ok<JsonElement>();
        Assert.Equal("The Back Room", changed.GetProperty("venue").GetString());
        Assert.StartsWith("18:30", changed.GetProperty("closingTime").GetString(), StringComparison.Ordinal);
        Assert.Equal(12, changed.GetProperty("capacity").GetInt32());
        Assert.Equal(3, changed.GetProperty("tables").GetInt32());
        var cleared = await app.Organiser.Put(s, new { capacity = 0 }).Ok<JsonElement>();
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("capacity").ValueKind);
        Assert.Equal("The Back Room", cleared.GetProperty("venue").GetString());
        Assert.Equal(3, cleared.GetProperty("tables").GetInt32());

        await app.Organiser.Put(s, new { tables = -1 }).Refused(HttpStatusCode.BadRequest, "night-invalid");
        await app.Organiser.Put(s, new { venue = " " }).Refused(HttpStatusCode.BadRequest, "night-invalid");
        await app.Organiser.Put($"/api/game-nights/{Guid.NewGuid()}/settings", new { capacity = 5 }).Refused(HttpStatusCode.NotFound, "night-not-found");
        await app.Member.Put(s, new { capacity = 5 }).Forbidden();
        await app.Anonymous.Put(s, new { capacity = 5 }).Forbidden();

        // Only an open night changes.
        await app.Organiser.Post($"/api/game-nights/{id}/cancel").Ok();
        await app.Organiser.Put(s, new { capacity = 5 }).Refused(HttpStatusCode.Conflict, "night-not-open");
        GiveNoCount(changed, cleared);
    }

    /// <summary>A night's own answers say nothing of how many are coming: that is asked for by itself (#45).</summary>
    private static void GiveNoCount(params JsonElement[] nights) => Assert.All(nights, n =>
    {
        Assert.True(n.TryGetProperty("date", out _));
        Assert.False(n.TryGetProperty("registered", out _));
    });
}

/// <summary>
/// Night control over HTTP (contracts/http-api.md, Night control; FR-005, FR-055): the organiser opens, closes,
/// reopens and extends a night's phases; the dashboard and the WhatsApp reminder. Organisers only.
/// </summary>
public sealed class NightControlTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/night-control")]
    [Covers("POST", "/api/game-nights/{id:guid}/phases/{kind}/{action:regex(^(close|open|reopen|extend)$)}")]
    public async Task An_organiser_closes_and_reopens_voting()
    {
        var control = await app.Organiser.Get($"/api/night-control?night={app.Night.Value}").Ok<JsonElement>();
        // Each phase carries what it is for, whatever its mode calls it (#115).
        Assert.Equal(["HostCall", "Voting"], control.GetProperty("night").GetProperty("phases").EnumerateArray().Select(p => p.GetProperty("purpose").GetString()));
        Assert.Contains("Voting", control.GetRawText(), StringComparison.Ordinal);

        // Whether tables are published is given only when asked for, here and by a phase change; how many have picked always is.
        static bool? Published(JsonElement answer) =>
            answer.GetProperty("night").TryGetProperty("tablesPublished", out var p) ? p.GetBoolean() : null;
        Assert.Null(Published(control));
        Assert.False(Published(await app.Organiser.Get($"/api/night-control?night={app.Night.Value}&includeTablesPublished=true").Ok()));
        var picked = control.GetProperty("night").GetProperty("picked").GetInt32();
        Assert.Contains($"{picked} of 8 have picked", control.GetRawText(), StringComparison.Ordinal);

        var phases = $"/api/game-nights/{app.Night.Value}/phases";
        Assert.Null(Published(await app.Organiser.Post($"{phases}/Voting/close", new { until = (DateTimeOffset?)null }).Ok()));
        await app.Organiser.Post($"{phases}/Voting/close", new { until = (DateTimeOffset?)null }).Refused(HttpStatusCode.Conflict, "phase-closed");
        Assert.False(Published(await app.Organiser.Post($"{phases}/Voting/reopen?includeTablesPublished=true", new { until = DateTimeOffset.UtcNow.AddDays(2) }).Ok()));
        await app.Organiser.Post($"{phases}/Voting/extend", new { until = DateTimeOffset.UtcNow.AddDays(3) }).Ok();
        await app.Organiser.Post($"{phases}/NoSuchPhase/close", new { until = (DateTimeOffset?)null }).Refused(HttpStatusCode.NotFound, "phase-not-found");
        // #114: names are the night's mode's phase ids, taken in any case or by place as always; the JSON keeps the ids.
        await app.Organiser.Post($"{phases}/voting/extend", new { until = DateTimeOffset.UtcNow.AddDays(4) }).Ok();
        await app.Organiser.Post($"{phases}/1/extend", new { until = DateTimeOffset.UtcNow.AddDays(5) }).Ok();
        await app.Organiser.Post($"{phases}/2/close", new { until = (DateTimeOffset?)null }).Refused(HttpStatusCode.NotFound, "phase-not-found");
        var kinds = (await app.Organiser.Get($"/api/night-control?night={app.Night.Value}").Ok<JsonElement>()).GetRawText();
        Assert.Contains("\"kind\":\"HostCall\"", kinds, StringComparison.Ordinal);
        Assert.Contains("\"kind\":\"Voting\"", kinds, StringComparison.Ordinal);

        await app.Member.Get("/api/night-control").Forbidden("organisers-only");
        await app.Anonymous.Get("/api/night-control").Forbidden();
        await app.Member.Post($"{phases}/Voting/close", new { until = (DateTimeOffset?)null }).Forbidden();
        await app.Anonymous.Post($"{phases}/Voting/close", new { until = (DateTimeOffset?)null }).Forbidden();
    }

    [Fact]
    [Covers("GET", "/api/dashboard")]
    [Covers("GET", "/api/game-nights/{id:guid}/reminder/whatsapp")]
    public async Task An_organiser_sees_the_dashboard_and_the_reminder()
    {
        var dashboard = await app.Organiser.Get("/api/dashboard").Ok<DashboardView>();
        Assert.Equal(app.Night.Value, dashboard.GameNightId);
        Assert.Equal(8, dashboard.Registered);
        Assert.Equal(6, dashboard.Offered);
        Assert.False((await app.Organiser.Get("/api/dashboard").Ok()).TryGetProperty("tablesPublished", out _));
        Assert.False((await app.Organiser.Get("/api/dashboard?includeTablesPublished=true").Ok()).GetProperty("tablesPublished").GetBoolean());

        // The night's phases, each with what it is for: a stage is one of a mode's four choices, never a phase (lexicon).
        var answer = await app.Organiser.Get("/api/dashboard").Ok<JsonElement>();
        Assert.Equal(["HostCall", "Voting"], answer.GetProperty("phases").EnumerateArray().Select(p => p.GetProperty("purpose").GetString()!));
        Assert.False(answer.TryGetProperty("stages", out _));

        var reminder = await app.Organiser.Get($"/api/game-nights/{app.Night.Value}/reminder/whatsapp").Ok<JsonElement>();
        Assert.Contains("/n/", reminder.GetRawText(), StringComparison.Ordinal);
        // The same text as Organise gives; the link in it is encrypted afresh each time.
        static string WithoutLink(string text) => text[..text.IndexOf("http", StringComparison.Ordinal)];
        Assert.Equal(WithoutLink(dashboard.WhatsAppReminder), WithoutLink(reminder.GetString()!));
        await app.Organiser.Get($"/api/game-nights/{app.NextNight.Value}/reminder/whatsapp").Refused(HttpStatusCode.BadRequest, "not-current");

        await app.Member.Get("/api/dashboard").Forbidden();
        await app.Anonymous.Get("/api/dashboard").Forbidden();
        await app.Member.Get($"/api/game-nights/{app.Night.Value}/reminder/whatsapp").Forbidden();
    }
}

/// <summary>
/// Signing up over HTTP: through the club link for a name-only member (contracts/http-api.md, Open link; FR-003,
/// FR-032) and signed in for an account holder (Members, /api/me/nights).
/// </summary>
public sealed class SignUpTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Link => $"/api/n/{app.ClubLink}";

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    [Covers("POST", "/api/n/{link}/people")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/registrations")]
    [Covers("DELETE", "/api/n/{link}/nights/{nightId:guid}/registrations/{personId:guid}")]
    public async Task A_newcomer_adds_their_name_signs_up_and_withdraws_through_the_link()
    {
        var nights = await app.Anonymous.Get($"{Link}/nights").Ok<AttendeeNightsView>();
        Assert.Equal("Sample Board Game Club", nights.ClubName);
        Assert.Contains(nights.Nights, n => n.GameNightId == app.Night.Value);
        Assert.Null(nights.SignedInAs);
        // No list of names is sent, so no account details either (FR-032, FR-314-2).
        Assert.DoesNotContain("@", System.Text.Json.JsonSerializer.Serialize(nights), StringComparison.Ordinal);

        var kit = await app.Anonymous.Post($"{Link}/people", new { name = "Kit" }).Ok<JsonElement>();
        var kitId = kit.GetProperty("id").GetGuid();
        await app.Anonymous.Post($"{Link}/people", new { name = "Kit" }).Refused(HttpStatusCode.Conflict, "name-taken");
        await app.Anonymous.Post($"{Link}/people", new { name = "" }).Refused(HttpStatusCode.BadRequest, "name-required");

        var n = $"{Link}/nights/{app.Night.Value}";
        await app.Anonymous.Post($"{n}/registrations", new { personId = kitId }).Ok();
        await app.Anonymous.Post($"{n}/registrations", new { personId = kitId }).Refused(HttpStatusCode.Conflict, "already-registered");
        var night = await app.Anonymous.Get($"{n}/").Ok<OpenLinkView>();
        Assert.Contains(night.RegisteredPeople!, p => p.Id == kitId);

        await app.Anonymous.Delete($"{n}/registrations/{kitId}").Ok();
        // An account holder is signed up or out only by them, signed in (403 account-holder).
        await app.Anonymous.Delete($"{n}/registrations/{app.Dana.Value}").Refused(HttpStatusCode.Forbidden, "account-holder");
        await app.Anonymous.Post($"{n}/registrations", new { personId = app.Blair.Value }).Refused(HttpStatusCode.Forbidden, "account-holder");

        await app.Anonymous.Get($"/api/n/not-the-link/nights").Refused(HttpStatusCode.NotFound, "link-invalid");
    }

    [Fact]
    [Covers("GET", "/api/me/nights")]
    [Covers("GET", "/api/me/nights/{id:guid}")]
    [Covers("PUT", "/api/me/nights/{id:guid}/registration")]
    [Covers("DELETE", "/api/me/nights/{id:guid}/registration")]
    public async Task A_member_signs_up_for_a_night_and_withdraws()
    {
        var mine = await app.As(app.Ellis).Get("/api/me/nights").Ok<JsonElement>();
        Assert.Contains(app.NextNight.Value.ToString(), mine.GetRawText(), StringComparison.Ordinal);

        await app.As(app.Ellis).Put($"/api/me/nights/{app.NextNight.Value}/registration").Ok();
        var night = await app.As(app.Ellis).Get($"/api/me/nights/{app.NextNight.Value}").Ok<JsonElement>();
        Assert.Contains(app.Ellis.Value.ToString(), night.GetRawText(), StringComparison.OrdinalIgnoreCase);
        await app.As(app.Ellis).Delete($"/api/me/nights/{app.NextNight.Value}/registration").Ok();

        await app.As(app.Ellis).Put($"/api/me/nights/{Guid.NewGuid()}/registration").Refused(HttpStatusCode.NotFound, "night-not-found");
        await app.Anonymous.Get("/api/me/nights").Forbidden();
        await app.Anonymous.Put($"/api/me/nights/{app.NextNight.Value}/registration").Forbidden();
    }
}
