using System.Text.RegularExpressions;

namespace GameKnights.Tests.E2E;

/// <summary>
/// UX-0001: every response carries a Server-Timing header (time before answering, database commands, calls to
/// the app's own API), so a slow first response can be measured on the live site without touching data.
/// </summary>
[Collection(AppCollection.Name)]
public class ServerTimingTests(RunningApp app)
{
    [Fact]
    public async Task A_page_says_how_long_it_took_and_how_much_was_database_and_api()
    {
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };

        using var page = await http.GetAsync(new Uri(app.ClubLinkPath, UriKind.Relative), TestContext.Current.CancellationToken);
        var timing = string.Join(",", page.Headers.GetValues("Server-Timing"));

        Assert.Matches(new Regex(@"app;dur=\d+(\.\d)?"), timing);
        Assert.Matches(new Regex(@"db;dur=[\d.]+;desc=""\d+ commands"""), timing);
        Assert.Matches(new Regex(@"api;dur=[\d.]+;desc=""[1-9]\d* calls"""), timing);
    }

    [Fact]
    public async Task An_api_call_counts_its_database_commands()
    {
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };

        using var api = await http.GetAsync(new Uri("api/n/" + app.ClubLinkPath.Split('/')[^1] + "/nights", UriKind.Relative), TestContext.Current.CancellationToken);
        var timing = string.Join(",", api.Headers.GetValues("Server-Timing"));

        Assert.Matches(new Regex(@"db;dur=[\d.]+;desc=""[1-9]\d* commands"""), timing);
    }
}
