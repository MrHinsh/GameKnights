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
        new { question = "How can we make the app better?", moment = "whole-night chosen while viewing the night", answer = text, mayContact = contact };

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
        Assert.Equal("whole-night chosen while viewing the night", mine[0].GetProperty("moment").GetString());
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
    public async Task Feedback_goes_with_the_club_export_and_is_deleted_with_the_person()
    {
        await app.Member.Post("/api/app-feedback", Answer("In the export")).NoContent();
        using (var export = await app.SystemAdmin.GetAsync("/api/admin/export/club.json", TestContext.Current.CancellationToken))
        {
            var text = await export.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(export.IsSuccessStatusCode, text);
            Assert.Contains("In the export", text, StringComparison.Ordinal);
        }

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();
        var fk = db.Model.FindEntityType(typeof(GameKnights.People.Domain.AppFeedback))!.GetForeignKeys().Single();
        Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior);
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
        Assert.All([GameKnights.People.Contracts.AppFeedbackMoments.ViewingNight, GameKnights.People.Contracts.AppFeedbackMoments.OfferingGames, GameKnights.People.Contracts.AppFeedbackMoments.RankingGames],
            m => Assert.Contains($"\"{m}\"", says, StringComparison.Ordinal));
        Assert.Equal(0, says.Count(c => c == '"') % 2);
    }
}