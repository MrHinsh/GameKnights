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
public sealed class FeedbackApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    /// <summary>The giver's id, however PersonId is written (a value or an object).</summary>
    private static Guid PersonOf(System.Text.Json.JsonElement f) => f.GetProperty("person").GetProperty("id") is var id && id.ValueKind == System.Text.Json.JsonValueKind.Object ? id.EnumerateObject().First().Value.GetGuid() : f.GetProperty("person").GetProperty("id").GetGuid();

    private static object Answer(string text, bool contact = false) =>
        new { question = "How can we make the app better?", askedWhere = "Switching back to Sheet view", answer = text, contactOk = contact };

    [Fact]
    [Covers("POST", "/api/feedback")]
    [Covers("GET", "/api/system/feedback")]
    public async Task Sent_feedback_is_read_by_system_administrators_newest_first_with_who_gave_it()
    {
        Assert.True((await app.Member.Post("/api/feedback", Answer("First: bigger buttons")).Ok()).GetBoolean());
        Assert.True((await app.Host.Post("/api/feedback", Answer("Second: show the sheet", contact: true)).Ok()).GetBoolean());

        var list = (await app.SystemAdmin.Get("/api/system/feedback").Ok()).EnumerateArray().ToList();
        var mine = list.Where(f => f.GetProperty("answer").GetString()!.StartsWith("First", StringComparison.Ordinal) || f.GetProperty("answer").GetString()!.StartsWith("Second", StringComparison.Ordinal)).ToList();
        Assert.Equal(["Second: show the sheet", "First: bigger buttons"], mine.Select(f => f.GetProperty("answer").GetString()!).ToArray());
        Assert.Equal(app.Casey.Value, PersonOf(mine[0]));
        Assert.True(mine[0].GetProperty("contactOk").GetBoolean());
        Assert.Equal("Switching back to Sheet view", mine[0].GetProperty("askedWhere").GetString());
    }

    [Fact]
    [Covers("POST", "/api/feedback")]
    public async Task Too_long_feedback_is_refused_empty_feedback_keeps_nothing_and_nobody_known_is_asked_for_a_name()
    {
        await app.Member.Post("/api/feedback", Answer(new string('x', 1001))).Refused(HttpStatusCode.BadRequest, "feedback-too-long");
        Assert.False((await app.Member.Post("/api/feedback", Answer("  ")).Ok()).GetBoolean());
        await app.Anonymous.Post("/api/feedback", Answer("Hello")).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
    }

    [Fact]
    [Covers("POST", "/api/feedback")]
    public async Task A_name_only_member_sends_feedback_through_the_club_link_cookie()
    {
        var browser = app.NewClient();
        var frankie = app.NameOnly.Values.First();
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={frankie.Value}")) { }

        Assert.True((await browser.Post("/api/feedback", Answer("From a name-only member")).Ok()).GetBoolean());
        var list = (await app.SystemAdmin.Get("/api/system/feedback").Ok()).EnumerateArray();
        Assert.Contains(list, f => f.GetProperty("answer").GetString() == "From a name-only member" && PersonOf(f) == frankie.Value);
    }

    [Fact]
    [Covers("GET", "/api/system/feedback")]
    public async Task Only_system_administrators_read_feedback()
    {
        await app.Member.Get("/api/system/feedback").Refused(HttpStatusCode.Forbidden, "system-admin-only");
        await app.PlainOrganiser.Get("/api/system/feedback").Refused(HttpStatusCode.Forbidden, "system-admin-only");
        await app.Anonymous.Get("/api/system/feedback").Refused(HttpStatusCode.Forbidden, "system-admin-only");
    }

    [Fact]
    [Covers("POST", "/api/feedback")]
    public async Task Feedback_goes_with_the_club_export_and_is_deleted_with_the_person()
    {
        await app.Member.Post("/api/feedback", Answer("In the export")).Ok();
        using (var export = await app.SystemAdmin.GetAsync("/api/admin/export/club.json", TestContext.Current.CancellationToken))
        {
            var text = await export.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True(export.IsSuccessStatusCode, text);
            Assert.Contains("In the export", text, StringComparison.Ordinal);
        }

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PeopleDbContext>();
        var fk = db.Model.FindEntityType(typeof(GameKnights.People.Domain.Feedback))!.GetForeignKeys().Single();
        Assert.Equal(DeleteBehavior.Cascade, fk.DeleteBehavior);
    }
}
