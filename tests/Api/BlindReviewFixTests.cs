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

        var read = await app.Member.Get($"/api/me/nights/{app.Night.Value}/ballot").Ok<BallotView>();
        Assert.DoesNotContain(splendor, read.RememberedOk ?? []);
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
