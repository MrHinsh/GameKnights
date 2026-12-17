using System.Net;
using System.Text.Json;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>
/// Joining with one name field (FR-314-1, FR-101-4, board 17d): <c>GET /api/n/{link}/people/suggest?q=</c> returns
/// club names that start like the typed text, each with only its id, name and a "came before" flag.
/// </summary>
public sealed class NameSuggestTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Link => $"/api/n/{app.ClubLink}";

    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task Under_two_letters_is_refused()
    {
        await app.Anonymous.Get($"{Link}/people/suggest?q=F").Refused(HttpStatusCode.BadRequest, "suggest-too-short");
        await app.Anonymous.Get($"{Link}/people/suggest?q=%20%20").Refused(HttpStatusCode.BadRequest, "suggest-too-short");
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task A_name_is_found_by_the_start_of_any_of_its_words_with_only_id_name_and_came_before()
    {
        var added = await app.Anonymous.Post($"{Link}/people", new { name = "Zoë Quartermaine" }).Ok<JsonElement>();
        var id = added.GetProperty("id").GetGuid();

        var byFirst = await app.Anonymous.Get($"{Link}/people/suggest?q=zoe").Ok<JsonElement>();
        var bySurname = await app.Anonymous.Get($"{Link}/people/suggest?q=QUAR").Ok<JsonElement>();

        var hit = Assert.Single(byFirst.EnumerateArray());
        Assert.Equal(id, hit.GetProperty("id").GetGuid());
        Assert.Equal("Zoë Quartermaine", hit.GetProperty("name").GetString());
        Assert.False(hit.GetProperty("cameBefore").GetBoolean());
        // Never a date, nor anything else: exactly the three fields.
        Assert.Equal(["cameBefore", "id", "name"], hit.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Contains(bySurname.EnumerateArray(), h => h.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task At_most_eight_names_come_back_and_two_people_sharing_a_start_stay_distinct()
    {
        for (var i = 0; i < 10; i++)
        {
            await app.Anonymous.Post($"{Link}/people", new { name = $"Yardley {i}" }).Ok();
        }

        var hits = await app.Anonymous.Get($"{Link}/people/suggest?q=yard").Ok<JsonElement>();

        Assert.Equal(8, hits.GetArrayLength());
        Assert.Equal(8, hits.EnumerateArray().Select(h => h.GetProperty("id").GetGuid()).Distinct().Count());
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task People_not_on_the_pick_list_are_not_suggested()
    {
        // Account holders sign in; they were never on the club link's list of names, so they are not suggested.
        var hits = await app.Anonymous.Get($"{Link}/people/suggest?q=Dana").Ok<JsonElement>();

        Assert.DoesNotContain(hits.EnumerateArray(), h => h.GetProperty("id").GetGuid() == app.Dana.Value);
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task An_unknown_link_is_not_found()
    {
        await app.Anonymous.Get("/api/n/not-a-link/people/suggest?q=Fr").Refused(HttpStatusCode.NotFound, "link-invalid");
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    public async Task The_nights_view_sends_no_list_of_names()
    {
        // FR-314-2: the full known-name list is no longer sent to anyone with the club link.
        var json = await app.Anonymous.Get($"{Link}/nights").Ok<JsonElement>();
        var night = await app.Anonymous.Get($"{Link}/nights/{app.Night.Value}/").Ok<JsonElement>();

        Assert.False(json.TryGetProperty("knownNames", out _));
        Assert.False(night.TryGetProperty("knownNames", out _));
        var name = app.NameOnly.Keys.First(n => !night.GetRawText().Contains(n, StringComparison.Ordinal));
        Assert.DoesNotContain(name, json.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    public async Task The_viewer_named_by_the_page_gets_their_own_name_back_alone()
    {
        var (name, id) = app.NameOnly.First();
        var json = await app.Anonymous.Get($"{Link}/nights?you={id.Value}").Ok<JsonElement>();

        Assert.Equal(name, json.GetProperty("you").GetProperty("name").GetString());
    }
}

/// <summary>FR-101-4: the suggest operation is limited to 20 calls a minute per link and caller.</summary>
public sealed class NameSuggestLimitTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task The_twenty_first_call_in_a_minute_is_refused_and_a_withdrawn_link_is_not_found()
    {
        var link = $"/api/n/{app.ClubLink}";
        for (var i = 0; i < 20; i++)
        {
            await app.Member.Get($"{link}/people/suggest?q=Fr").Ok();
        }

        await app.Member.Get($"{link}/people/suggest?q=Fr").Refused(HttpStatusCode.TooManyRequests, "suggest-rate-limited");
        // Another caller has their own allowance.
        await app.Host.Get($"{link}/people/suggest?q=Fr").Ok();

        await app.Organiser.Post("/api/club-link/reset").Ok();
        await app.Host.Get($"{link}/people/suggest?q=Fr").Refused(HttpStatusCode.NotFound, "link-invalid");
    }
}
