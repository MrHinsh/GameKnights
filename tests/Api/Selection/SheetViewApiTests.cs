using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Selection;

/// <summary>
/// Sheet view (#113, User Story 1; contracts/api.md GetSheetViewAsync): one call returns every card to everyone, the
/// caller's own marked isMine, the published tables or none, and the Useful links as the board's four text blocks.
/// No operation on the sheet takes a person id other than the caller's; organisers keep their "for member" tools.
/// </summary>
public sealed class SheetViewApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Sheet => $"/api/nights/{app.Night.Value}/sheet";

    private static List<JsonElement> Cards(JsonElement sheet) => [.. sheet.GetProperty("participants").EnumerateArray()];

    private static JsonElement Card(JsonElement sheet, Guid person) => Cards(sheet).Single(c => c.GetProperty("id").GetGuid() == person);

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/sheet")]
    public async Task A_member_sees_every_card_with_only_their_own_marked_as_theirs()
    {
        var sheet = await app.Member.Get(Sheet).Ok();

        Assert.Equal(app.Night.Value, sheet.GetProperty("night").GetProperty("gameNightId").GetGuid());
        Assert.True(Cards(sheet).Count > 1, "Everyone's cards are on the sheet");
        Assert.True(Card(sheet, app.Dana.Value).GetProperty("isMine").GetBoolean());
        Assert.All(Cards(sheet).Where(c => c.GetProperty("id").GetGuid() != app.Dana.Value), c => Assert.False(c.GetProperty("isMine").GetBoolean()));

        // Picks are shown in order, 1st to 3rd; Dana voted in the sample club.
        Assert.Equal(3, Card(sheet, app.Dana.Value).GetProperty("picks").GetArrayLength());

        // Hosts take the first rows of the Voting column, in host order (board: Host NN and Participant NN are the same person).
        var hosts = sheet.GetProperty("hosts").EnumerateArray().Select(h => h.GetProperty("personId").GetGuid()).ToList();
        Assert.NotEmpty(hosts);
        Assert.Equal(hosts, Cards(sheet).Take(hosts.Count).Select(c => c.GetProperty("id").GetGuid()).Where(hosts.Contains).ToList());

        // Tables are not published yet: the Tables column is empty.
        Assert.Equal(JsonValueKind.Null, sheet.GetProperty("tables").ValueKind);
        Assert.False(sheet.GetProperty("tablesPublished").GetBoolean());

        // Useful links: the board's four text blocks, text only.
        Assert.Equal(
            ["Nominated Games Info", "YouTube Tutorials", "I'd Like to Play", "Club link - Copy Here"],
            sheet.GetProperty("links").EnumerateArray().Select(l => l.GetProperty("title").GetString()!).ToArray());
        Assert.DoesNotContain("http", sheet.GetProperty("links").GetRawText(), StringComparison.OrdinalIgnoreCase);

        // Voting is open on the first night; the host call is closed.
        Assert.True(sheet.GetProperty("myPhase").GetProperty("votingOpen").GetBoolean());
        Assert.False(sheet.GetProperty("myPhase").GetProperty("hostCallOpen").GetBoolean());
    }

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/sheet")]
    public async Task A_name_only_member_is_known_by_the_club_link_cookie_with_no_person_id_sent()
    {
        var browser = app.NewClient();
        var before = await browser.Get($"{Sheet}?link={Uri.EscapeDataString(app.ClubLink)}").Ok();
        var frankie = app.NameOnly.Values.First(p => Cards(before).All(c => c.GetProperty("id").GetGuid() != p.Value));
        using (await browser.Get($"/attend/remember?link={Uri.EscapeDataString(app.ClubLink)}&person={frankie.Value}")) { }

        // Not coming yet, so no card is theirs; the call still knows them (no 401).
        var sheet = await browser.Get(Sheet).Ok();
        Assert.All(Cards(sheet), c => Assert.False(c.GetProperty("isMine").GetBoolean()));
        Assert.Equal(frankie.Value, sheet.GetProperty("signedInAs").GetGuid());

        await browser.Post($"/api/n/{app.ClubLink}/nights/{app.Night.Value}/registrations", new { personId = frankie.Value }).Ok();
        sheet = await browser.Get(Sheet).Ok();
        Assert.True(Card(sheet, frankie.Value).GetProperty("isMine").GetBoolean());
    }

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/sheet")]
    public async Task A_visitor_with_the_club_link_sees_the_sheet_with_no_card_theirs_and_without_it_is_refused()
    {
        var visitor = app.NewClient();
        await visitor.Get(Sheet).Refused(HttpStatusCode.Unauthorized, "sign-in-or-name-required");
        await visitor.Get($"{Sheet}?link=bad-link").Refused(HttpStatusCode.NotFound, "link-invalid");

        var sheet = await visitor.Get($"{Sheet}?link={Uri.EscapeDataString(app.ClubLink)}").Ok();
        Assert.All(Cards(sheet), c => Assert.False(c.GetProperty("isMine").GetBoolean()));
        Assert.Equal(JsonValueKind.Null, sheet.GetProperty("signedInAs").ValueKind);
    }

    [Fact]
    public void No_operation_on_the_sheet_takes_a_person_id()
    {
        var sheetRoutes = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText is { } r && r.Contains("/sheet", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(sheetRoutes);
        Assert.All(sheetRoutes, e => Assert.DoesNotContain(e.RoutePattern.Parameters, p => p.Name.Contains("person", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/sheet")]
    public async Task An_organiser_gets_no_edit_on_anyone_elses_card_and_keeps_the_for_member_tools()
    {
        var sheet = await app.Organiser.Get(Sheet).Ok();
        Assert.All(Cards(sheet).Where(c => c.GetProperty("id").GetGuid() != app.Alex.Value), c => Assert.False(c.GetProperty("isMine").GetBoolean()));
        Assert.All(sheet.GetProperty("hosts").EnumerateArray().Where(h => h.GetProperty("personId").GetGuid() != app.Alex.Value),
            h => Assert.False(h.GetProperty("isMine").GetBoolean()));

        // sign_up_for_member still works for an organiser.
        var gus = app.NameOnly["Gus"];
        await app.Organiser.Put($"/api/game-nights/{app.Night.Value}/registrations/{gus.Value}", new { registered = true }).Ok();
        sheet = await app.Organiser.Get(Sheet).Ok();
        Assert.False(Card(sheet, gus.Value).GetProperty("isMine").GetBoolean());

        // nominate_for_member still works on a night whose host call is open.
        using var nominated = await app.Organiser.Post($"/api/game-nights/{app.NextNight.Value}/nominations/for/{gus.Value}", new { bggId = 13, preferred = false });
        Assert.NotEqual(HttpStatusCode.Forbidden, nominated.StatusCode);
        Assert.NotEqual(HttpStatusCode.NotFound, nominated.StatusCode);
    }

    /// <summary>A night not open yet (its Host call has not started, FR-055d) says so, as the Night page does: nobody signs up.</summary>
    [Fact]
    [Covers("GET", "/api/nights/{nightId:guid}/sheet")]
    public async Task A_night_whose_host_call_has_not_started_is_not_open_yet()
    {
        var ct = TestContext.Current.CancellationToken;
        Assert.False((await app.Member.Get(Sheet).Ok()).GetProperty("myPhase").GetProperty("notOpenYet").GetBoolean());

        var night = await NotOpenYetNight.CreateAsync(app.Services, app.Alex, () => app.Services.GetRequiredService<GameKnights.Workers.Dispatch.OutboxDispatcher>().DispatchPendingAsync(ct), ct);

        var sheet = await app.Member.Get($"/api/nights/{night.Value}/sheet").Ok();
        Assert.True(sheet.GetProperty("myPhase").GetProperty("notOpenYet").GetBoolean());
    }
}

/// <summary>Makes a one-off night whose phases have not started: its Host call opens in ten days (FR-055d).</summary>
internal static class NotOpenYetNight
{
    public static async Task<GameKnights.SharedKernel.GameNightId> CreateAsync(IServiceProvider services, GameKnights.SharedKernel.PersonId organiser, Func<Task> deliver, CancellationToken ct)
    {
        GameKnights.SharedKernel.GameNightId night;
        using (var scope = services.CreateScope())
        {
            var opened = await scope.ServiceProvider.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>().CreateOneOffAsync(
                new GameKnights.GameNights.Contracts.OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(170), new TimeOnly(19, 0), null, "Not open yet", null, null), organiser, ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            night = opened.Value!.Id;
        }

        await deliver(); // the night's phases are set up from its GameNightOpened event
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameKnights.Selection.Data.SelectionDbContext>();
            var phases = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                db.Set<GameKnights.Selection.Domain.Phases.Phase>().Where(p => p.GameNightId == night), ct);
            Assert.NotEmpty(phases);
            foreach (var phase in phases)
            {
                db.Entry(phase).Property(p => p.OpensAt).CurrentValue = phase.Kind == "HostCall" ? DateTimeOffset.UtcNow.AddDays(10) : null;
                db.Entry(phase).Property(p => p.ClosesAt).CurrentValue = null;
            }

            await db.SaveChangesAsync(ct);
        }

        return night;
    }
}
