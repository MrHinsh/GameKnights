using System.Net.Http.Json;
using System.Text.Json;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Teach answers on the ballot through the club link, with no account (FR-016d): a voter says which
/// games they need a teach for; their ballot keeps it, and the night's public page never shows it.
/// </summary>
[Collection(AppCollection.Name)]
public class TeachAnswerJourneyTests(RunningApp app)
{
    [Fact]
    public async Task A_name_only_voter_answers_Needs_a_teach_and_only_their_ballot_shows_it()
    {
        var ct = TestContext.Current.CancellationToken;
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var night = "/api" + app.NightPath;

        var joined = await http.PostAsJsonAsync(night + "/registrations", new { name = "Tamsin Teach" }, ct);
        joined.EnsureSuccessStatusCode();
        var personId = (await joined.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();

        var view = await http.GetFromJsonAsync<JsonElement>(night, ct);
        var games = view.GetProperty("offeredGames").EnumerateArray().Select(g => g.GetProperty("game").GetProperty("id").GetGuid()).Take(2).ToList();
        Assert.Equal(2, games.Count);

        // No answers: the ballot saves.
        var plain = await http.PutAsJsonAsync($"{night}/ballots/{personId}", new { ranks = new[] { games[0] }, ok = new[] { games[1] }, no = Array.Empty<Guid>() }, ct);
        plain.EnsureSuccessStatusCode();

        // Needs a teach for the 1st choice, knows the OK game; an answer for a game not on the ballot is dropped.
        var saved = await http.PutAsJsonAsync($"{night}/ballots/{personId}", new
        {
            ranks = new[] { games[0] },
            ok = new[] { games[1] },
            no = Array.Empty<Guid>(),
            teach = new Dictionary<Guid, string> { [games[0]] = "NeedsTeach", [games[1]] = "KnowsGame", [Guid.NewGuid()] = "NeedsTeach" },
        }, ct);
        saved.EnsureSuccessStatusCode();

        var ballot = await http.GetFromJsonAsync<JsonElement>($"{night}/ballots/{personId}", ct);
        var teach = ballot.GetProperty("teach");
        Assert.Equal("NeedsTeach", teach.GetProperty(games[0].ToString()).GetString());
        Assert.Equal("KnowsGame", teach.GetProperty(games[1].ToString()).GetString());
        Assert.Equal(2, teach.EnumerateObject().Count());

        // The night's page, open to anyone with the link, carries no teach answer.
        var page = await http.GetStringAsync(night, ct);
        Assert.DoesNotContain("NeedsTeach", page);
        Assert.DoesNotContain("KnowsGame", page);
    }
}
