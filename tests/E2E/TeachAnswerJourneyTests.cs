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
    /// <summary>
    /// Where a browser says which name-only member it is, as the join step does (FR-305-9: each person changes only
    /// their own picks). <paramref name="nightPath"/> is "/n/{link}/nights/{id}".
    /// </summary>
    internal static string Remember(string nightPath, Guid person)
    {
        var segments = nightPath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var link = segments[Array.IndexOf(segments, "n") + 1];
        return $"/attend/remember?link={link}&person={person}";
    }

    [Fact]
    public async Task A_name_only_voter_answers_Needs_a_teach_and_only_their_ballot_shows_it()
    {
        var ct = TestContext.Current.CancellationToken;
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var night = "/api" + app.NightPath;

        var joined = await http.PostAsJsonAsync(night + "/registrations", new { name = "Tamsin Teach" }, ct);
        joined.EnsureSuccessStatusCode();
        var personId = (await joined.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();

        // This browser is Tamsin's: each person changes only their own picks (FR-305-9).
        await http.GetAsync(Remember(app.NightPath, personId), ct);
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
