using System.Net;
using GameKnights.People.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api;

/// <summary>
/// Feedback about the app (#113, User Story 3; contracts/api.md): anyone the app knows sends it, the server adds who and
/// when; only system administrators read it, newest first. It goes with the club's data in the export and is deleted
/// with the person.
/// </summary>
public sealed class AppFeedbackApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    /// <summary>The giver's id, however PersonId is written (a value or an object).</summary>
    private static Guid PersonOf(System.Text.Json.JsonElement f) => f.GetProperty("person").GetProperty("id") is var id && id.ValueKind == System.Text.Json.JsonValueKind.Object ? id.EnumerateObject().First().Value.GetGuid() : f.GetProperty("person").GetProperty("id").GetGuid();

    private static object Answer(string text, bool contact = false) =>
        new { question = "How can we make the app better?", moment = "whole-night-chosen-while-reading-night", answer = text, mayContact = contact };

    [Fact]
    [Covers("POST", "/api/app-feedback")]
    [Covers("GET", "/api/app-feedback")]
    public async Task Sent_feedback_is_read_by_system_administrators_newest_first_with_who_gave_it()
    {
        await app.Member.Post("/api/app-feedback", Answer("First: bigger buttons")).NoContent();
        await app.Host.Post("/api/app-feedback", Answer("Second: show the sheet", contact: true)).NoContent();

        var list = (await app.SystemAdmin.Get("/api/app-feedback").Ok()).EnumerateArray().ToList();
        var mine = list.Where(f => f.GetProperty("answer").GetString()!.StartsWith("First", StringComparison.Ordinal) || f.GetProperty("answer").GetString()!.StartsWith("Second", StringComparison.Ordinal)).ToList();
        Assert.Equal(["Second: show the sheet", "First: bigger buttons"], mine.Select(f => f.GetProperty("answer").GetString()!).ToArray());
        Assert.Equal(app.Casey.Value, PersonOf(mine[0]));
        Assert.True(mine[0].GetProperty("mayContact").GetBoolean());
        Assert.Equal("whole-night-chosen-while-reading-night", mine[0].GetProperty("moment").GetString());
    }

    [Fact]
    [Covers("POST", "/api/app-feedback")]
    public async Task Too_long_feedback_is_refused_empty_feedback_keeps_nothing_and_nobody_known_is_asked_for_a_name()
    {
        await app.Member.Post("/api/app-feedback", Answer(new string('x', 1001))).Refused(HttpStatusCode.BadRequest, "answer-too-long");
        var before = (await app.SystemAdmin.Get("/api/app-feedback").Ok()).GetArrayLength();
        await app.Member.Post("/api/app-feedback", Answer("  ")).NoContent();
        Assert.Equal(before, (await app.SystemAdmin.Get("/api/app-feedback").Ok()).GetArrayLength());
        await app.Anonymous.Post("/api/app-feedback", Answer("Hello")).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
    }

    [Fact]
    [Covers("POST", "/api/app-feedback")]
    public async Task A_name_only_member_sends_feedback_through_the_club_link_cookie()
    {
        var browser = app.NewClient();
        var frankie = app.NameOnly.Values.First();
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={frankie.Value}")) { }

        await browser.Post("/api/app-feedback", Answer("From a name-only member")).NoContent();
        var list = (await app.SystemAdmin.Get("/api/app-feedback").Ok()).EnumerateArray();
        Assert.Contains(list, f => f.GetProperty("answer").GetString() == "From a name-only member" && PersonOf(f) == frankie.Value);
    }

    [Fact]
    [Covers("GET", "/api/app-feedback")]
    public async Task Only_system_administrators_read_feedback()
    {
        await app.Member.Get("/api/app-feedback").Refused(HttpStatusCode.Forbidden, "not-system-admin");
        await app.PlainOrganiser.Get("/api/app-feedback").Refused(HttpStatusCode.Forbidden, "not-system-admin");
        await app.Anonymous.Get("/api/app-feedback").Refused(HttpStatusCode.Forbidden, "not-system-admin");
    }

    [Fact]
    [Covers("POST", "/api/app-feedback")]
    public async Task Feedback_goes_with_the_club_export()
    {
        await app.Member.Post("/api/app-feedback", Answer("In the export")).NoContent();
        using (var export = await app.SystemAdmin.GetAsync("/api/admin/export/club.json", TestContext.Current.CancellationToken))
        {
            var text = await export.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(export.IsSuccessStatusCode, text);
            Assert.Contains("In the export", text, StringComparison.Ordinal);
        }
    }

    /// <summary>A person removed from the database takes their feedback with them, and nobody else's: the database does it, whatever removes them.</summary>
    [Fact]
    [Covers("GET", "/api/app-feedback")]
    public async Task Feedback_is_deleted_with_the_person_who_gave_it()
    {
        var ct = TestContext.Current.CancellationToken;
        GameKnights.SharedKernel.PersonId leaver;
        using (var scope = app.Services.CreateScope())
        {
            leaver = (await scope.ServiceProvider.GetRequiredService<GameKnights.People.Contracts.IAddNameOnlyMember>()
                .AddAsync("Leaver " + Guid.NewGuid().ToString("N")[..6], null, GameKnights.SharedKernel.Events.Channel.OpenLink, ct)).Value!.Id;
        }

        var tag = Guid.NewGuid().ToString("N");
        await (await app.AttendeeAsAsync(leaver)).Post("/api/app-feedback", Answer("Goes " + tag)).NoContent();
        await app.Member.Post("/api/app-feedback", Answer("Stays " + tag)).NoContent();
        async Task<string[]> Listed() => [.. (await app.SystemAdmin.Get("/api/app-feedback").Ok()).EnumerateArray()
            .Select(f => f.GetProperty("answer").GetString()!).Where(a => a.EndsWith(tag, StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
        Assert.Equal(["Goes " + tag, "Stays " + tag], await Listed());

        using (var scope = app.Services.CreateScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<PeopleDbContext>().People.Where(p => p.Id == leaver).ExecuteDeleteAsync(ct));
        }

        Assert.Equal(["Stays " + tag], await Listed());
        using (var scope = app.Services.CreateScope())
        {
            Assert.False(await scope.ServiceProvider.GetRequiredService<PeopleDbContext>().AppFeedback.AnyAsync(f => f.PersonId == leaver, ct));
        }
    }

    /// <summary>The yearly purge deletes in the database only what is over 365 days old.</summary>
    [Fact]
    public async Task The_purge_deletes_feedback_over_365_days_old_and_keeps_the_rest()
    {
        var ct = TestContext.Current.CancellationToken;
        var now = DateTimeOffset.UtcNow;
        var old = GameKnights.People.Domain.AppFeedback.Give(app.Dana, new GameKnights.People.Contracts.AppFeedbackRequest("Q", "Purge test", "Too old " + Guid.NewGuid(), false), now.AddDays(-366)).Value!;
        var kept = GameKnights.People.Domain.AppFeedback.Give(app.Dana, new GameKnights.People.Contracts.AppFeedbackRequest("Q", "Purge test", "Still kept " + Guid.NewGuid(), false), now.AddDays(-364)).Value!;
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();
            db.AppFeedback.AddRange(old, kept);
            await db.SaveChangesAsync(ct);
        }

        using (var scope = app.Services.CreateScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<GameKnights.People.Contracts.IPurgeAppFeedback>().PurgeAsync(ct) >= 1);
        }

        using (var scope = app.Services.CreateScope())
        {
            var ids = await scope.ServiceProvider.GetRequiredService<PeopleDbContext>().AppFeedback.Select(f => f.Id).ToListAsync(ct);
            Assert.DoesNotContain(old.Id, ids);
            Assert.Contains(kept.Id, ids);
        }
    }

    /// <summary>
    /// The purge deletes in the database, past SaveChanges: while a backup is restored it is refused like every other
    /// write, and it runs again once the restore is over.
    /// </summary>
    [Fact]
    public async Task The_purge_writes_nothing_while_a_backup_is_restored()
    {
        var ct = TestContext.Current.CancellationToken;
        var old = GameKnights.People.Domain.AppFeedback.Give(app.Dana, new GameKnights.People.Contracts.AppFeedbackRequest("Q", "Purge test", "Restoring " + Guid.NewGuid(), false), DateTimeOffset.UtcNow.AddDays(-400)).Value!;
        async Task<T> Use<T>(Func<IServiceProvider, Task<T>> use)
        {
            using var scope = app.Services.CreateScope();
            return await use(scope.ServiceProvider);
        }

        Task<bool> Kept() => Use(sp => sp.GetRequiredService<PeopleDbContext>().AppFeedback.AnyAsync(f => f.Id == old.Id, ct));
        await using (app.Services.GetRequiredService<GameKnights.Host.Persistence.Maintenance>().Enter())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Use(sp => sp.GetRequiredService<GameKnights.People.Contracts.IPurgeAppFeedback>().PurgeAsync(ct)));
        }

        await Use(async sp =>
        {
            var db = sp.GetRequiredService<PeopleDbContext>();
            db.AppFeedback.Add(old);
            return await db.SaveChangesAsync(ct);
        });
        await using (app.Services.GetRequiredService<GameKnights.Host.Persistence.Maintenance>().Enter())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Use(sp => sp.GetRequiredService<GameKnights.People.Contracts.IPurgeAppFeedback>().PurgeAsync(ct)));
            Assert.True(await Kept());
        }

        await Use(sp => sp.GetRequiredService<GameKnights.People.Contracts.IPurgeAppFeedback>().PurgeAsync(ct));
        Assert.False(await Kept());
    }

    /// <summary>give_app_feedback says what happened: the API answers 204 whether or not there was anything to keep.</summary>
    [Fact]
    [Covers("POST", "/api/app-feedback")]
    public async Task The_give_app_feedback_tool_says_whether_it_was_kept_and_why_it_was_refused()
    {
        var ct = TestContext.Current.CancellationToken;
        var api = ToolApi.For(app.Member);
        async Task<bool> Has(string answer) => (await app.SystemAdmin.Get("/api/app-feedback").Ok()).EnumerateArray().Any(f => f.GetProperty("moment").GetString() == "An assistant" && f.GetProperty("answer").GetString() == answer);

        Assert.StartsWith("There was nothing to keep", await GameKnights.People.Mcp.AppFeedbackTools.GiveAppFeedback(api, "Q", "An assistant", "  ", false, ct), StringComparison.Ordinal);
        Assert.False(await Has(""));
        Assert.Equal("Your feedback is sent.", await GameKnights.People.Mcp.AppFeedbackTools.GiveAppFeedback(api, "Q", "An assistant", "By tool", false, ct));
        Assert.True(await Has("By tool"));
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => GameKnights.People.Mcp.AppFeedbackTools.GiveAppFeedback(api, "Q", "An assistant", new string('x', 1001), false, ct));
        Assert.Contains("answer-too-long", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>The tool's description gives an assistant the three moments the app itself sends, each in full, and every quote it opens it closes.</summary>
    [Fact]
    public void The_give_app_feedback_tool_describes_every_moment_the_app_sends()
    {
        var says = typeof(GameKnights.People.Mcp.AppFeedbackTools).GetMethod(nameof(GameKnights.People.Mcp.AppFeedbackTools.GiveAppFeedback))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false).Cast<System.ComponentModel.DescriptionAttribute>().Single().Description;
        Assert.All(["whole-night-chosen-while-reading-night", "whole-night-chosen-while-nominating", "whole-night-chosen-while-ranking"],
            m => Assert.Contains($"\"{m}\"", says, StringComparison.Ordinal));
        Assert.Equal(0, says.Count(c => c == '"') % 2);
    }

    /// <summary>
    /// The filters are dates in the club's local time, both included, as in the audit trail: in Dublin's summer a day starts at
    /// 23:00 UTC the evening before. The API and the assistant read the same.
    /// </summary>
    [Fact]
    [Covers("GET", "/api/app-feedback")]
    public async Task Feedback_is_read_from_one_date_to_another_both_included_in_the_clubs_local_time()
    {
        var ct = TestContext.Current.CancellationToken;
        var tag = $"Dates {Guid.NewGuid():N}";
        using (var scope = app.Services.CreateScope())
        {
            var alex = scope.ServiceProvider.GetRequiredService<GameKnights.Membership.Contracts.IChangeClubSettings>();
            Assert.True((await alex.ChangeAsync(new GameKnights.Membership.Contracts.ClubSettingsChange(TimeZone: "Europe/Dublin"), app.Alex, ct)).IsSuccess);
            var db = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();
            // The club's 10 July 2026 runs from 23:00 UTC on the 9th to 23:00 UTC on the 10th.
            foreach (var (says, at) in new[] { ("before", "2026-07-09T22:59:00Z"), ("first minute", "2026-07-09T23:01:00Z"), ("last minute", "2026-07-10T22:59:00Z"), ("after", "2026-07-10T23:01:00Z") })
            {
                db.AppFeedback.Add(GameKnights.People.Domain.AppFeedback.Give(app.Dana, new GameKnights.People.Contracts.AppFeedbackRequest("Q", tag, says, false),
                    DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture)).Value!);
            }

            await db.SaveChangesAsync(ct);
        }

        async Task<string[]> ReadAsync(string query) => [.. (await app.SystemAdmin.Get($"/api/app-feedback{query}").Ok()).EnumerateArray()
            .Where(f => f.GetProperty("moment").GetString() == tag).Select(f => f.GetProperty("answer").GetString()!)];
        Assert.Equal(["last minute", "first minute"], await ReadAsync("?from=2026-07-10&to=2026-07-10"));
        Assert.Equal(["after", "last minute", "first minute"], await ReadAsync("?from=2026-07-10"));
        Assert.Equal(["last minute", "first minute", "before"], await ReadAsync("?to=2026-07-10"));
        await app.SystemAdmin.Get("/api/app-feedback?from=2026-07-11&to=2026-07-10").Refused(HttpStatusCode.BadRequest, "dates-invalid");

        var day = new DateOnly(2026, 7, 10);
        var tool = await GameKnights.People.Mcp.AppFeedbackTools.ListAppFeedback(ToolApi.For(app.SystemAdmin), ct, from: day, to: day);
        Assert.Equal(["last minute", "first minute"], tool.Where(f => f.Moment == tag).Select(f => f.Answer).ToArray());
    }
}
