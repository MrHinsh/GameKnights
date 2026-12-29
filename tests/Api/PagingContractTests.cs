using System.Net;
using System.Text.Json;

namespace GameKnights.Tests.Api;

/// <summary>
/// T028 (FR-309-2, FR-101-6): the shared paging contract on the long-list operations, with and without parameters. With
/// none, each answers as before; with page and pageSize it carries total, page and pageSize; a page past the end gives the
/// last page; a pageSize other than 25 or 50 is a 400.
/// </summary>
public sealed class PagingContractTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static void IsPage(JsonElement page, int size, int? at = null)
    {
        Assert.Equal(size, page.GetProperty("pageSize").GetInt32());
        Assert.True(page.GetProperty("total").GetInt32() >= 0);
        var last = Math.Max(1, (page.GetProperty("total").GetInt32() + size - 1) / size);
        Assert.Equal(at ?? last, page.GetProperty("page").GetInt32());
    }

    [Fact]
    [Covers("GET", "/api/audit")]
    public async Task Audit_pages_searches_filters_and_clamps()
    {
        var plain = await app.Organiser.Get("/api/audit").Ok();
        Assert.Equal(50, plain.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, plain.GetProperty("page").GetInt32());

        var first = await app.Organiser.Get("/api/audit?page=1&pageSize=25").Ok();
        IsPage(first, 25, 1);
        Assert.True(first.GetProperty("entries").GetArrayLength() <= 25);

        var past = await app.Organiser.Get("/api/audit?page=9999&pageSize=25").Ok();
        IsPage(past, 25);
        Assert.True(past.GetProperty("entries").GetArrayLength() > 0);

        var kind = first.GetProperty("entries")[0].GetProperty("kind").GetString()!;
        var filtered = await app.Organiser.Get($"/api/audit?filter={kind}&pageSize=50").Ok();
        Assert.All(filtered.GetProperty("entries").EnumerateArray(), e => Assert.Equal(kind, e.GetProperty("kind").GetString()));

        var found = await app.Organiser.Get($"/api/audit?search={Uri.EscapeDataString(kind)}&pageSize=25").Ok();
        Assert.True(found.GetProperty("total").GetInt32() > 0);
        var none = await app.Organiser.Get("/api/audit?search=zzzz-nothing-zzzz&pageSize=25").Ok();
        Assert.Equal(0, none.GetProperty("total").GetInt32());

        await app.Organiser.Get("/api/audit?pageSize=10").Refused(HttpStatusCode.BadRequest, "page-size");

        // The choices to filter by are left out unless asked for, on any page.
        foreach (var choice in (string[])["kinds", "nights", "people"])
        {
            Assert.False(first.TryGetProperty(choice, out _));
        }

        foreach (var page in (int[])[1, 9999])
        {
            var asked = await app.Organiser.Get($"/api/audit?page={page}&pageSize=25&includeChoices=true").Ok();
            Assert.Contains(kind, asked.GetProperty("kinds").EnumerateArray().Select(k => k.GetString()));
            Assert.True(asked.GetProperty("nights").GetArrayLength() > 0);
            Assert.True(asked.GetProperty("people").GetArrayLength() > 0);
        }
    }

    [Fact]
    [Covers("GET", "/api/past-nights/")]
    public async Task Past_nights_page_and_clamp_and_return_every_night_without_paging()
    {
        var plain = await app.Member.Get("/api/past-nights").Ok();
        Assert.Equal(plain.GetProperty("matching").GetInt32(), plain.GetProperty("nights").GetArrayLength());
        Assert.Equal(plain.GetProperty("matching").GetInt32(), plain.GetProperty("total").GetInt32());

        IsPage(await app.Member.Get("/api/past-nights?page=1&pageSize=25").Ok(), 25, 1);
        IsPage(await app.Member.Get("/api/past-nights?page=9999&pageSize=50").Ok(), 50);
        var cancelled = await app.Member.Get("/api/past-nights?filter=cancelled").Ok();
        Assert.All(cancelled.GetProperty("nights").EnumerateArray(), n => Assert.Equal("Cancelled", n.GetProperty("status").GetString()));

        await app.Member.Get("/api/past-nights?pageSize=10").Refused(HttpStatusCode.BadRequest, "page-size");
        await app.Member.Get("/api/past-nights?filter=sometimes").Refused(HttpStatusCode.BadRequest, "filter-invalid");
    }

    [Fact]
    [Covers("GET", "/api/past-nights/")]
    public async Task Past_nights_check_the_page_size_even_when_the_year_and_filter_disagree()
    {
        var plain = await app.Member.Get("/api/past-nights?includeYears=true").Ok();
        var years = plain.GetProperty("years").GetArrayLength();
        // The years are given only when asked.
        Assert.False((await app.Member.Get("/api/past-nights").Ok()).TryGetProperty("years", out _));

        await app.Member.Get("/api/past-nights?year=2025&filter=2026&pageSize=10").Refused(HttpStatusCode.BadRequest, "page-size");

        var clash = await app.Member.Get("/api/past-nights?year=2025&filter=2026&page=1&pageSize=50&includeYears=true").Ok();
        Assert.Equal(0, clash.GetProperty("total").GetInt32());
        Assert.Equal(50, clash.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, clash.GetProperty("page").GetInt32());
        Assert.Equal(years, clash.GetProperty("years").GetArrayLength());
    }

    [Fact]
    [Covers("GET", "/api/series")]
    public async Task Series_answer_a_list_without_parameters_and_a_page_with_them()
    {
        var plain = await app.Organiser.Get("/api/series").Ok();
        Assert.Equal(JsonValueKind.Array, plain.ValueKind);

        var page = await app.Organiser.Get("/api/series?page=9999&pageSize=25").Ok();
        IsPage(page, 25);
        Assert.Equal(plain.GetArrayLength(), page.GetProperty("total").GetInt32());

        var none = await app.Organiser.Get("/api/series?search=zzzz-nothing-zzzz").Ok();
        Assert.Equal(0, none.GetProperty("total").GetInt32());

        await app.Organiser.Get("/api/series?pageSize=7").Refused(HttpStatusCode.BadRequest, "page-size");
        await app.Organiser.Get("/api/series?filter=sometimes").Refused(HttpStatusCode.BadRequest, "filter-invalid");
    }

    [Fact]
    [Covers("GET", "/api/me/nights")]
    public async Task The_nights_list_answers_as_before_without_parameters_and_pages_with_them()
    {
        var plain = await app.Member.Get("/api/me/nights").Ok();
        Assert.Equal(JsonValueKind.Null, plain.GetProperty("total").ValueKind);

        var page = await app.Member.Get("/api/me/nights?page=9999&pageSize=25").Ok();
        IsPage(page, 25);
        Assert.Equal(plain.GetProperty("nights").GetArrayLength(), page.GetProperty("total").GetInt32());

        var coming = await app.Member.Get("/api/me/nights?filter=coming").Ok();
        Assert.True(coming.GetProperty("total").GetInt32() <= page.GetProperty("total").GetInt32());

        // Each list gives what its readers show, and leaves out the rest: the member's gives the hosts and whether tables are published, the link's who is waiting.
        Assert.All(plain.GetProperty("nights").EnumerateArray(), n =>
        {
            Assert.Equal(JsonValueKind.Array, n.GetProperty("hostIds").ValueKind);
            Assert.NotEqual(JsonValueKind.Null, n.GetProperty("tablesPublished").ValueKind);
            Assert.False(n.TryGetProperty("waitingList", out _));
            // Whether a place must be waited for can't be told without that list, unless the night is full.
            Assert.Equal(n.GetProperty("full").GetBoolean(), n.TryGetProperty("mustWaitForPlace", out _));
        });
        var link = await app.Anonymous.Get($"/api/n/{app.ClubLink}/nights").Ok();
        Assert.All(link.GetProperty("nights").EnumerateArray(), n =>
        {
            Assert.False(n.TryGetProperty("hostIds", out _));
            Assert.False(n.TryGetProperty("tablesPublished", out _));
            Assert.Equal(JsonValueKind.Array, n.GetProperty("waitingList").ValueKind);
            Assert.NotEqual(JsonValueKind.Null, n.GetProperty("mustWaitForPlace").ValueKind);
        });

        await app.Member.Get("/api/me/nights?pageSize=100").Refused(HttpStatusCode.BadRequest, "page-size");
        await app.Member.Get("/api/me/nights?filter=sometimes").Refused(HttpStatusCode.BadRequest, "filter-invalid");
    }

    [Fact]
    [Covers("GET", "/api/collection")]
    public async Task The_collection_takes_search_page_size_players_and_playing_time()
    {
        var plain = await app.Member.Get("/api/collection").Ok();
        Assert.Equal(24, plain.GetProperty("pageSize").GetInt32());

        var sized = await app.Member.Get("/api/collection?pageSize=25&page=9999").Ok();
        Assert.Equal(25, sized.GetProperty("pageSize").GetInt32());
        var matching = sized.GetProperty("matching").GetInt32();
        Assert.Equal(Math.Max(1, (matching + 24) / 25), sized.GetProperty("page").GetInt32());

        var many = await app.Member.Get("/api/collection?players=99").Ok();
        Assert.Equal(0, many.GetProperty("matching").GetInt32());
        var shortGames = await app.Member.Get("/api/collection?playTime=short&pageSize=50").Ok();
        Assert.All(shortGames.GetProperty("games").EnumerateArray(), g => Assert.True(g.GetProperty("game").GetProperty("playingTimeMinutes").GetInt32() <= 30));
        var none = await app.Member.Get("/api/collection?search=zzzz-nothing-zzzz").Ok();
        Assert.Equal(0, none.GetProperty("matching").GetInt32());

        await app.Member.Get("/api/collection?pageSize=24").Refused(HttpStatusCode.BadRequest, "page-size");
        await app.Member.Get("/api/collection?playTime=forever").Refused(HttpStatusCode.BadRequest, "play-time-invalid");
    }
}
