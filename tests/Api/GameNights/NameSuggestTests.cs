using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>
/// Joining with one name field (FR-314-1, FR-101-4, board 17d): <c>GET /api/n/{link}/people/suggest?q=</c> returns
/// club names that start like the typed text, each with only its id, name and the date they last came ("last came {date}").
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
    public async Task A_name_is_found_by_the_start_of_any_of_its_words_with_only_id_name_and_last_came()
    {
        var added = await app.Anonymous.Post($"{Link}/people", new { name = "Zoë Quartermaine" }).Ok<JsonElement>();
        var id = added.GetProperty("id").GetGuid();

        var byFirst = await app.Anonymous.Get($"{Link}/people/suggest?q=zoe").Ok<JsonElement>();
        var bySurname = await app.Anonymous.Get($"{Link}/people/suggest?q=QUAR").Ok<JsonElement>();

        var hit = Assert.Single(byFirst.EnumerateArray());
        Assert.Equal(id, hit.GetProperty("id").GetGuid());
        Assert.Equal("Zoë Quartermaine", hit.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, hit.GetProperty("lastCame").ValueKind);
        // Someone new never came, so has no date; nothing else is returned: exactly the three fields.
        Assert.Equal(["id", "lastCame", "name"], hit.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Contains(bySurname.EnumerateArray(), h => h.GetProperty("id").GetGuid() == id);
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task At_most_five_names_come_back_and_two_people_sharing_a_start_stay_distinct()
    {
        for (var i = 0; i < 10; i++)
        {
            await app.Anonymous.Post($"{Link}/people", new { name = $"Yardley {i}" }).Ok();
        }

        var hits = await app.Anonymous.Get($"{Link}/people/suggest?q=yard").Ok<JsonElement>();

        Assert.Equal(5, hits.GetArrayLength());
        Assert.Equal(5, hits.EnumerateArray().Select(h => h.GetProperty("id").GetGuid()).Distinct().Count());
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
    public async Task Only_name_only_members_are_suggested_never_an_account_holder_or_a_merged_name()
    {
        // FR-101-4: suggestions are the club's name-only members alone. No hide flag exists; these are the people never shown.
        var (_, accountId) = await app.NewAccountAsync("quillon.account@example.test", "Quillon Account");
        var added = await app.Anonymous.Post($"{Link}/people", new { name = "Quillon Nameonly" }).Ok<JsonElement>();
        var nameOnly = added.GetProperty("id").GetGuid();
        var merged = (await app.Anonymous.Post($"{Link}/people", new { name = "Quillon Merged" }).Ok<JsonElement>()).GetProperty("id").GetGuid();

        var before = await app.Anonymous.Get($"{Link}/people/suggest?q=Quil").Ok<JsonElement>();
        Assert.Contains(before.EnumerateArray(), h => h.GetProperty("id").GetGuid() == merged);

        await app.Organiser.Post($"/api/people/{merged}/merge", new { accountId }).Ok();
        var hits = (await app.Anonymous.Get($"{Link}/people/suggest?q=Quil").Ok<JsonElement>()).EnumerateArray()
            .Select(h => (Id: h.GetProperty("id").GetGuid(), Name: h.GetProperty("name").GetString())).ToList();

        Assert.Equal([(nameOnly, "Quillon Nameonly")], hits);
        Assert.DoesNotContain(hits, h => h.Id == accountId || h.Id == merged);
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
        var browser = await app.AttendeeAsAsync(id);
        var json = await browser.Get($"{Link}/nights?you={id.Value}").Ok<JsonElement>();

        Assert.Equal(name, json.GetProperty("you").GetProperty("name").GetString());
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/nights")]
    public async Task An_id_that_is_not_this_browsers_remembered_name_gets_no_name()
    {
        var (name, id) = app.NameOnly.First();
        var json = await app.Anonymous.Get($"{Link}/nights?you={id.Value}").Ok<JsonElement>();

        Assert.True(json.GetProperty("you").ValueKind == JsonValueKind.Null);
        Assert.DoesNotContain(name, json.GetRawText(), StringComparison.Ordinal);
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

/// <summary>
/// FR-101-4: the screens call the API from the web host, so the limit counts the browser the web host sealed for each
/// call, not the web host. Two browsers on one club night each get their own allowance; one browser is still limited;
/// a header the app did not seal counts for nothing.
/// </summary>
public sealed class ForwardedBrowserLimitTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Suggest => $"/api/n/{app.ClubLink}/people/suggest?q=Fr";

    private HttpRequestMessage From(string? sealedKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(Suggest, UriKind.Relative));
        if (sealedKey is not null)
        {
            request.Headers.Add(GameKnights.GameNights.Contracts.ForwardedCaller.Header, sealedKey);
        }

        return request;
    }

    private string SealFor(string browser) =>
        GameKnights.Web.Api.ForwardBrowser.Seal(app.Services.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(), browser);

    [Fact]
    [Covers("GET", "/api/n/{link}/people/suggest")]
    public async Task Each_browser_behind_the_web_host_has_its_own_allowance_and_a_forged_header_does_not()
    {
        // One web host (one client, one address) speaks for every browser.
        var webHost = app.NewClient();
        var first = SealFor($"browser:{Guid.NewGuid()}");
        var second = SealFor($"browser:{Guid.NewGuid()}");

        for (var i = 0; i < 20; i++)
        {
            using var ok = await webHost.SendAsync(From(first), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        using (var limited = await webHost.SendAsync(From(first), TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        }

        using (var other = await webHost.SendAsync(From(second), TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        }

        // A direct caller cannot make up a browser: an unsealed header counts against its own address.
        var direct = app.NewClient();
        for (var i = 0; i < 20; i++)
        {
            using var ok = await direct.SendAsync(From($"forged-{i}"), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        using var refused = await direct.SendAsync(From("forged-again"), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }
}
