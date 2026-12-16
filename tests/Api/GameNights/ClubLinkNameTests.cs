using System.Text.Json;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>
/// The club link shows each person by their "Your name", exactly as stored (docs/specs/rules.md, Your name;
/// constitution VIII; #42). It is unique in the club, so no one is shortened or told apart.
/// </summary>
public sealed class ClubLinkNameTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Link => $"/api/n/{app.ClubLink}";

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    [Covers("POST", "/api/n/{link}/people")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/registrations")]
    public async Task A_name_only_member_is_shown_on_the_club_link_by_their_name_as_typed()
    {
        var added = await app.Anonymous.Post($"{Link}/people", new { name = "Rowan T" }).Ok<JsonElement>();
        Assert.Equal("Rowan T", added.GetProperty("name").GetString());
        var id = added.GetProperty("id").GetGuid();
        await app.Anonymous.Post($"{Link}/nights/{app.Night.Value}/registrations", new { personId = id }).Ok();

        var nights = await app.Anonymous.Get($"{Link}/nights").Ok<AttendeeNightsView>();
        var night = await app.Anonymous.Get($"{Link}/nights/{app.Night.Value}/").Ok<OpenLinkView>();

        Assert.Contains(nights.KnownNames, p => p.Id == id && p.Name == "Rowan T");
        Assert.Contains(night.KnownNames, p => p.Id == id && p.Name == "Rowan T");
        Assert.Contains(night.RegisteredPeople, p => p.Id == id && p.Name == "Rowan T");
        Assert.Contains(night.Participants, p => p.Id == id && p.FirstName == "Rowan T");
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    public async Task People_who_share_a_first_name_are_shown_by_their_own_names_unchanged()
    {
        var a = (await app.Anonymous.Post($"{Link}/people", new { name = "Quinn Kirkwood" }).Ok<JsonElement>()).GetProperty("id").GetGuid();
        var b = (await app.Anonymous.Post($"{Link}/people", new { name = "Quinny" }).Ok<JsonElement>()).GetProperty("id").GetGuid();

        var nights = await app.Anonymous.Get($"{Link}/nights").Ok<AttendeeNightsView>();
        string Name(Guid id) => nights.KnownNames.Single(p => p.Id == id).Name;

        Assert.Equal("Quinn Kirkwood", Name(a));
        Assert.Equal("Quinny", Name(b));
    }
}
