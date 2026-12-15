using System.Net;
using System.Net.Http.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.Seating.Contracts;

namespace GameKnights.Tests.Api.Membership;

/// <summary>
/// The audit trail's origin and restricted entries, and the last system admin kept (FR-031a, FR-054a, T263): each entry
/// says where the change came from (a screen, the API, an AI assistant), Keep-apart entries keep their details until an
/// organiser expands them, and two system admins removing each other at once leave one.
/// </summary>
public sealed class AuditTrailTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Covers("GET", "/api/audit")]
    public async Task Each_entry_says_where_the_change_came_from()
    {
        await app.Organiser.Post("/api/people/name-only", new { name = "Straight From The Api" }).Ok<MembersView>();
        using (var mcp = new HttpRequestMessage(HttpMethod.Post, "/api/people/name-only") { Content = JsonContent.Create(new { name = "Asked An Assistant" }) })
        {
            mcp.Headers.Add("X-GameKnights-Origin", "Mcp");
            using var answer = await app.Organiser.SendAsync(mcp, Ct);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        }

        var trail = await app.Organiser.Get("/api/audit?kind=NameOnlyMemberAdded&pageSize=200").Ok<AuditView>();
        Assert.Equal("The API", trail.Entries.Single(e => (e.After ?? "").Contains("Straight From The Api", StringComparison.Ordinal)).Origin);
        Assert.Equal("An AI assistant", trail.Entries.Single(e => (e.After ?? "").Contains("Asked An Assistant", StringComparison.Ordinal)).Origin);
    }

    [Fact]
    public async Task A_keep_apart_entry_shows_its_details_only_when_expanded()
    {
        await app.Organiser.Post("/api/seating/placement-rules/KeepApart/pairs", new KeepApartPairInput(app.Ellis.Value, app.NameOnly["Jo"].Value)).Ok<PlacementRulesView>();

        var listed = await app.Organiser.Get("/api/audit?kind=PlacementRulesChanged&pageSize=200").Ok<AuditView>();
        var row = Assert.Single(listed.Entries, e => e.Restricted);
        Assert.Null(row.Before);
        Assert.DoesNotContain("pair added", row.After, StringComparison.Ordinal);

        var expanded = await app.Organiser.Get("/api/audit?kind=PlacementRulesChanged&pageSize=200&expand=true").Ok<AuditView>();
        Assert.Contains("pair added", Assert.Single(expanded.Entries, e => e.Restricted).After, StringComparison.Ordinal);
        await app.Member.Get("/api/audit?expand=true").Forbidden("organisers-only");
    }

    [Fact]
    [Covers("DELETE", "/api/admin/system-admins/{personId:guid}")]
    public async Task Two_system_admins_removing_each_other_at_once_leave_one()
    {
        await app.SystemAdmin.Put($"/api/admin/system-admins/{app.Blair.Value}").Ok();

        var answers = await Task.WhenAll(
            app.SystemAdmin.Delete($"/api/admin/system-admins/{app.Blair.Value}"),
            app.PlainOrganiser.Delete($"/api/admin/system-admins/{app.Alex.Value}"));
        var statuses = answers.Select(a => a.StatusCode).ToList();
        foreach (var a in answers)
        {
            a.Dispose();
        }

        var admins = await app.SystemAdmin.Get("/api/admin/system-admins").Status() == HttpStatusCode.OK
            ? await app.SystemAdmin.Get("/api/admin/system-admins").Ok<SystemAdminsView>()
            : await app.PlainOrganiser.Get("/api/admin/system-admins").Ok<SystemAdminsView>();
        Assert.NotEmpty(admins.Admins);
        Assert.Contains(HttpStatusCode.OK, statuses);
        Assert.True(statuses.All(s => s is HttpStatusCode.OK or HttpStatusCode.Conflict or HttpStatusCode.Forbidden), string.Join(", ", statuses));
    }
}
