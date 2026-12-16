using System.Text.Json;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>
/// The club link shows people by first name, with their surname's initial only when another person on the page shares
/// the first name, and enough of the surname to tell them apart when the initial is shared too (docs/specs/rules.md,
/// First names; constitution VIII). Name-only members too (#42).
/// </summary>
public sealed class ClubLinkNameTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Link => $"/api/n/{app.ClubLink}";

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    [Covers("POST", "/api/n/{link}/people")]
    [Covers("POST", "/api/n/{link}/nights/{nightId:guid}/registrations")]
    public async Task A_name_only_member_is_shown_on_the_club_link_by_first_name_only()
    {
        var added = await app.Anonymous.Post($"{Link}/people", new { name = "Rowan Tasker" }).Ok<JsonElement>();
        Assert.Equal("Rowan", added.GetProperty("name").GetString());
        var id = added.GetProperty("id").GetGuid();
        await app.Anonymous.Post($"{Link}/nights/{app.Night.Value}/registrations", new { personId = id }).Ok();

        var nights = await app.Anonymous.Get($"{Link}/nights").Ok<JsonElement>();
        var night = await app.Anonymous.Get($"{Link}/nights/{app.Night.Value}/").Ok<OpenLinkView>();

        Assert.DoesNotContain("Tasker", nights.GetRawText(), StringComparison.Ordinal);
        Assert.Contains(night.KnownNames, p => p.Id == id && p.Name == "Rowan");
        Assert.Contains(night.RegisteredPeople, p => p.Id == id && p.Name == "Rowan");
        Assert.Contains(night.Participants, p => p.Id == id && p.FirstName == "Rowan");
        Assert.DoesNotContain(night.KnownNames.Concat(night.RegisteredPeople), p => p.Name.Contains("Tasker", StringComparison.Ordinal));
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    public async Task Two_name_only_members_who_share_a_first_name_and_initial_are_told_apart_without_the_full_surname()
    {
        var a = (await app.Anonymous.Post($"{Link}/people", new { name = "Quinn Kirkwood" }).Ok<JsonElement>()).GetProperty("id").GetGuid();
        var b = (await app.Anonymous.Post($"{Link}/people", new { name = "Quinn Kowalski" }).Ok<JsonElement>()).GetProperty("id").GetGuid();
        var c = (await app.Anonymous.Post($"{Link}/people", new { name = "Quinn Abbott" }).Ok<JsonElement>()).GetProperty("id").GetGuid();

        var nights = await app.Anonymous.Get($"{Link}/nights").Ok<AttendeeNightsView>();
        string Name(Guid id) => nights.KnownNames.Single(p => p.Id == id).Name;

        Assert.Equal("Quinn Ki.", Name(a));
        Assert.Equal("Quinn Ko.", Name(b));
        Assert.Equal("Quinn A.", Name(c));
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    public async Task Two_name_only_members_who_differ_only_by_a_middle_name_are_told_apart()
    {
        var a = (await app.Anonymous.Post($"{Link}/people", new { name = "Tamsin Orrell" }).Ok<JsonElement>()).GetProperty("id").GetGuid();
        var b = (await app.Anonymous.Post($"{Link}/people", new { name = "Tamsin Jo Orrell" }).Ok<JsonElement>()).GetProperty("id").GetGuid();

        var nights = await app.Anonymous.Get($"{Link}/nights").Ok<AttendeeNightsView>();
        string Name(Guid id) => nights.KnownNames.Single(p => p.Id == id).Name;

        Assert.NotEqual(Name(a), Name(b));
        Assert.Equal("Tamsin J. Orrell", Name(b));
    }
}
