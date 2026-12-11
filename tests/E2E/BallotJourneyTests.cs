using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The vote screen as one ballot (FR-016, FR-016d): picks, marks and teach answers are edited together and
/// saved by Save picks. On its own sample club, at both sizes.
/// </summary>
public class BallotJourneyTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Teach_answers_act_on_the_unsaved_picks_and_saving_picks_again_keeps_them(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        var name = $"Teachy{width}";
        var page = await NewPageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await page.GetByLabel("Not on the list? Type your name").FillAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = $"{name}'s picks", Exact = true })).ToBeVisibleAsync();
        await WaitUntilLive(page);

        // Pandemic is picked but not saved yet: its teach question is there already, and is answered.
        await page.GetByRole(AriaRole.Button, new() { Name = "1st: Pandemic" }).ClickAsync();
        var question = page.GetByRole(AriaRole.Group, new() { Name = "Do you know Pandemic?" });
        await question.GetByRole(AriaRole.Button, new() { Name = "Needs a teach" }).ClickAsync();
        await Assertions.Expect(question.GetByRole(AriaRole.Button, new() { Name = "Needs a teach" })).ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText($"{name}'s picks saved.")).ToBeAttachedAsync();

        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var night = "/api" + app.NightPath;
        var view = await http.GetFromJsonAsync<JsonElement>(night, ct);
        var person = PersonId(view, name);
        Assert.Equal("NeedsTeach", (await TeachAsync(http, night, person, ct)).GetValueOrDefault("Pandemic"));

        // Saving the picks again, with another game added, keeps the answer: picks and teaching are one ballot.
        var other = view.GetProperty("offeredGames").EnumerateArray().Select(g => g.GetProperty("game").GetProperty("name").GetString()!).First(n => n != "Pandemic");
        await page.GotoAsync($"{app.BaseUrl}{app.NightPath}/picks/{person}");
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Do you know Pandemic?" }).GetByRole(AriaRole.Button, new() { Name = "Needs a teach" }))
            .ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByRole(AriaRole.Button, new() { Name = $"2nd: {other}", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText($"{name}'s picks saved.")).ToBeAttachedAsync();
        var teach = await TeachAsync(http, night, person, ct, view);
        Assert.Equal("NeedsTeach", teach.GetValueOrDefault("Pandemic"));
        Assert.False(teach.ContainsKey(other));
    }

    private async Task<IPage> NewPageAsync(int width, int height) =>
        await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();

    private static Guid PersonId(JsonElement view, string name) =>
        view.GetProperty("registeredPeople").EnumerateArray()
            .First(p => p.EnumerateObject().Any(f => f.Value.ValueKind == JsonValueKind.String && f.Value.GetString()!.StartsWith(name, StringComparison.Ordinal)))
            .GetProperty("id").GetGuid();

    /// <summary>The voter's teach answers by game name, read from their ballot.</summary>
    private static async Task<Dictionary<string, string>> TeachAsync(HttpClient http, string night, Guid person, CancellationToken ct, JsonElement? view = null)
    {
        var games = (view ?? await http.GetFromJsonAsync<JsonElement>(night, ct)).GetProperty("offeredGames").EnumerateArray()
            .ToDictionary(g => g.GetProperty("game").GetProperty("id").GetGuid(), g => g.GetProperty("game").GetProperty("name").GetString()!);
        var ballot = await http.GetFromJsonAsync<JsonElement>($"{night}/ballots/{person}", ct);
        return ballot.TryGetProperty("teach", out var teach) && teach.ValueKind == JsonValueKind.Object
            ? teach.EnumerateObject().ToDictionary(kv => games[Guid.Parse(kv.Name)], kv => kv.Value.GetString()!)
            : [];
    }

    private static Task WaitUntilLive(IPage page) =>
        Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
}
