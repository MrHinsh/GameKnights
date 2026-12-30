using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Api;

/// <summary>
/// #101 blind review fixes: marks an organiser casts are not the member's remembered marks; the old Policies address
/// redirects; the audit search finds a person by name in the query; picks in place order; the players filter falls back
/// when the remembered value is not a number; moving one policy is one change.
/// </summary>
public sealed class BlindReviewFixTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    public async Task Marks_an_organiser_casts_for_a_member_are_not_remembered_as_theirs()
    {
        var splendor = await app.GameAsync("Splendor");
        var ballots = $"/api/game-nights/{app.Night.Value}/ballots/{app.Dana.Value}";
        await app.Organiser.Put(ballots, new BallotInput([], [splendor], [])).Ok();
        await app.Organiser.Put(ballots, new BallotInput([], [], [])).Ok();

        var read = await app.Member.Get($"/api/me/nights/{app.Night.Value}/ballot?includeRemembered=true").Ok<BallotView>();
        Assert.DoesNotContain(splendor, read.RememberedOk!);
    }

    [Fact]
    public async Task The_old_placement_rules_address_goes_to_policies()
    {
        var r = await app.Anonymous.Get("/organiser/placement-rules");
        Assert.Equal(HttpStatusCode.MovedPermanently, r.StatusCode);
        Assert.Equal("/organiser/policies", r.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_audit_search_finds_what_a_person_did_by_their_name()
    {
        await app.As(app.Ellis).Put($"/api/me/nights/{app.Night.Value}/ballot", new BallotInput([], [], [])).Ok();
        var found = await app.Organiser.Get("/api/audit?search=ellis&pageSize=25").Ok();
        Assert.True(found.GetProperty("total").GetInt32() > 0);
        Assert.Contains(found.GetProperty("entries").EnumerateArray(), e => e.GetProperty("actor").GetString()?.Contains("Ellis", StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task The_audit_search_finds_a_night_by_the_name_the_row_shows()
    {
        await app.As(app.Ellis).Put($"/api/me/nights/{app.Night.Value}/ballot", new BallotInput([], [], [])).Ok();
        var night = await app.Organiser.Get($"/api/audit?nightId={app.Night.Value}&pageSize=25").Ok();
        var shown = night.GetProperty("entries").EnumerateArray().First().GetProperty("subject").GetString()!.Split(" / ")[0];
        Assert.False(Guid.TryParse(shown, out _), "the night shows its name, not its id");

        var found = await app.Organiser.Get($"/api/audit?search={Uri.EscapeDataString(shown)}&pageSize=25").Ok();
        Assert.True(found.GetProperty("total").GetInt32() > 0);
        Assert.All(found.GetProperty("entries").EnumerateArray(), e => Assert.Contains(shown, Shown(e), StringComparison.CurrentCultureIgnoreCase));
    }

    [Fact]
    public async Task The_audit_search_finds_what_the_app_did_by_its_label()
    {
        var all = await app.Organiser.Get("/api/audit?pageSize=50").Ok();
        Assert.Contains(all.GetProperty("entries").EnumerateArray(), e => e.GetProperty("actor").GetString() == "The app");

        var found = await app.Organiser.Get("/api/audit?search=the%20app&pageSize=25").Ok();
        Assert.True(found.GetProperty("total").GetInt32() > 0);
        Assert.All(found.GetProperty("entries").EnumerateArray(), e => Assert.Contains("the app", Shown(e), StringComparison.CurrentCultureIgnoreCase));
    }

    [Fact]
    public async Task The_audit_search_never_matches_inside_a_raw_id()
    {
        await app.As(app.Ellis).Put($"/api/me/nights/{app.Night.Value}/ballot", new BallotInput([], [], [])).Ok();
        // A piece of Ellis's id: Ellis's rows show the name, never the id, so they must not match it.
        var piece = app.Ellis.Value.ToString("N")[..8];
        var note = $"note {piece} {Guid.NewGuid():N}";
        await RecordAsync(null, "BlindReviewNote", "club", note);

        var found = (await app.Organiser.Get($"/api/audit?search={piece}&pageSize=50").Ok()).GetProperty("entries").EnumerateArray().ToList();
        Assert.Contains(found, e => e.GetProperty("after").GetString() == note);
        Assert.DoesNotContain(found, e => e.GetProperty("actor").GetString()?.Contains("Ellis", StringComparison.Ordinal) == true);
        Assert.All(found, e => Assert.Contains(piece, Shown(e), StringComparison.CurrentCultureIgnoreCase));
    }

    [Fact]
    public async Task The_audit_search_matches_an_id_a_row_shows_because_nothing_names_it()
    {
        var unnamed = Guid.NewGuid();
        await RecordAsync(null, "BlindReviewUnnamed", unnamed.ToString(), null);
        var piece = unnamed.ToString()[..13];

        var found = (await app.Organiser.Get($"/api/audit?search={piece}&pageSize=50").Ok()).GetProperty("entries").EnumerateArray().ToList();
        var row = Assert.Single(found);
        Assert.Equal(unnamed.ToString(), row.GetProperty("subject").GetString());
    }

    [Fact]
    public async Task The_audit_search_finds_a_game_by_the_name_the_row_shows()
    {
        var splendor = await app.GameAsync("Splendor");
        var action = $"BlindReviewGame{Guid.NewGuid():N}"[..40];
        await RecordAsync(null, action, splendor.ToString(), null);

        var all = await app.Organiser.Get($"/api/audit?kind={action}&pageSize=25").Ok();
        var shown = Assert.Single(all.GetProperty("entries").EnumerateArray()).GetProperty("subject").GetString()!;
        Assert.False(Guid.TryParse(shown, out _), "the game shows its name, not its id");

        var found = await app.Organiser.Get($"/api/audit?kind={action}&search={Uri.EscapeDataString(shown)}&pageSize=25").Ok();
        Assert.Equal(1, found.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task The_audit_search_finds_a_cancelled_night_by_the_name_the_row_shows()
    {
        var name = $"Blind Review Cancelled {Guid.NewGuid().ToString("N")[..6]}";
        var night = await app.Organiser.Post("/api/game-nights", new { date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(23), startTime = "14:00", name }).Ok<System.Text.Json.JsonElement>();
        var idProp = night.GetProperty("id");
        var id = idProp.ValueKind == System.Text.Json.JsonValueKind.Object ? idProp.GetProperty("value").GetString()! : idProp.GetString()!;
        await app.Organiser.Post($"/api/game-nights/{id}/cancel").Ok();

        var found = await app.Organiser.Get($"/api/audit?search={Uri.EscapeDataString(name)}&pageSize=50").Ok();
        Assert.True(found.GetProperty("total").GetInt32() > 0);
        Assert.All(found.GetProperty("entries").EnumerateArray(), e => Assert.Contains(name, Shown(e), StringComparison.CurrentCultureIgnoreCase));
    }

    [Fact]
    public async Task The_audit_search_matches_an_unnamed_id_in_the_form_the_row_shows_it()
    {
        var unnamed = Guid.NewGuid().ToString("N").ToUpperInvariant();
        await RecordAsync(null, "BlindReviewUnnamedN", unnamed, null);

        var found = (await app.Organiser.Get($"/api/audit?search={unnamed[..12]}&pageSize=50").Ok()).GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(unnamed, Assert.Single(found).GetProperty("subject").GetString());
    }

    [Fact]
    public async Task The_audit_search_returns_only_the_rows_whose_shown_id_text_matches()
    {
        var id = Guid.NewGuid();
        var action = $"BlindReviewForms{Guid.NewGuid():N}"[..40];
        await RecordAsync(null, action, id.ToString("N"), null);
        await RecordAsync(null, action, id.ToString("D"), null);
        // Spans the first dash of the D form, so only the N form shows it.
        var piece = id.ToString("N")[5..11];

        var found = (await app.Organiser.Get($"/api/audit?kind={action}&search={piece}&pageSize=25").Ok()).GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(id.ToString("N"), Assert.Single(found).GetProperty("subject").GetString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-11)]
    public async Task A_date_range_finds_old_entries_whatever_offset_they_were_recorded_in(int offsetHours)
    {
        var action = $"BlindReviewOld{Guid.NewGuid():N}"[..40];
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-400);
        var at = new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero).ToOffset(TimeSpan.FromHours(offsetHours));
        await RecordAsync(null, action, "club", "old entry", at);

        var inRange = await app.Organiser.Get($"/api/audit?kind={action}&from={day.AddDays(-1):yyyy-MM-dd}&to={day.AddDays(1):yyyy-MM-dd}&pageSize=25").Ok();
        Assert.Equal(1, inRange.GetProperty("total").GetInt32());
        var outOfRange = await app.Organiser.Get($"/api/audit?kind={action}&from={day.AddDays(3):yyyy-MM-dd}&pageSize=25").Ok();
        Assert.Equal(0, outOfRange.GetProperty("total").GetInt32());
        var searched = await app.Organiser.Get($"/api/audit?kind={action}&search=old%20entry&pageSize=25").Ok();
        Assert.Equal(1, searched.GetProperty("total").GetInt32());
    }

    private async Task RecordAsync(GameKnights.SharedKernel.PersonId? actor, string action, string subject, string? after, DateTimeOffset? at = null)
    {
        using var scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(app.Services);
        var db = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<GameKnights.Membership.Data.MembershipDbContext>(scope.ServiceProvider);
        db.Audit.Add(GameKnights.Membership.Domain.AuditEntry.From(new Recorded(actor, GameKnights.SharedKernel.Events.Channel.SignedIn, action, subject, null, after) { OccurredAt = at ?? DateTimeOffset.UtcNow }));
        await db.SaveChangesAsync();
    }

    private sealed record Recorded(GameKnights.SharedKernel.PersonId? Actor, GameKnights.SharedKernel.Events.Channel Channel, string Action, string Subject, string? Before, string? After)
        : GameKnights.SharedKernel.Events.DomainEvent, GameKnights.SharedKernel.Events.IAuditableEvent;

    /// <summary>Everything an audit row shows.</summary>
    private static string Shown(System.Text.Json.JsonElement e) => string.Join(" | ",
        new[] { "when", "actor", "action", "subject", "before", "after" }
            .Select(p => e.TryGetProperty(p, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : ""));

    [Fact]
    public void Picks_show_in_place_order_skipping_empty_places_without_renumbering()
    {
        var (a, c) = (Guid.NewGuid(), Guid.NewGuid());
        var p = new ParticipantView(Guid.NewGuid(), "Sam", false, [a, c], [], Places: [a, Guid.Empty, c]);
        Assert.Equal([(a, 1), (c, 3)], GameKnights.GameNights.Razor.Pages.OpenLink.GameNightPage.PlacedPicks(p));
        var democracy = p with { Places = null };
        Assert.Equal([(a, 1), (c, 2)], GameKnights.GameNights.Razor.Pages.OpenLink.GameNightPage.PlacedPicks(democracy));
    }

    [Theory]
    [InlineData("4", 4)]
    [InlineData("four", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_players_filter_falls_back_when_not_a_number(string? remembered, int? expected) =>
        Assert.Equal(expected, GameKnights.Library.Razor.Pages.Collection.PlayersCount(remembered));

    [Theory]
    [InlineData(new[] { 0, 1, 2, 3 }, 0)]
    [InlineData(new[] { 1, 0, 2, 3 }, 1)]
    [InlineData(new[] { 0, 2, 3, 1 }, 1)]
    [InlineData(new[] { 3, 2, 1, 0 }, 3)]
    public void Moving_one_policy_is_one_change(int[] savedPositions, int moves) =>
        Assert.Equal(moves, GameKnights.Seating.Razor.Pages.Organiser.PlacementRules.Moves(savedPositions));
}
