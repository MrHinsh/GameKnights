using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.Events;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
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
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Pandemic" }).ClickAsync();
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
        await page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {other}", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText($"{name}'s picks saved.")).ToBeAttachedAsync();
        var teach = await TeachAsync(http, night, person, ct, view);
        Assert.Equal("NeedsTeach", teach.GetValueOrDefault("Pandemic"));
        Assert.False(teach.ContainsKey(other));
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_night_that_starts_as_STV_shows_OK_but_not_Not_for_me(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        var (night, game) = await StvNightAsync(width, ct);
        try
        {
            var name = $"Stevie{width}";
            var page = await NewPageAsync(width, height);
            await page.GotoAsync($"{app.BaseUrl}{app.ClubLinkPath}/nights/{night.Value}");
            await WaitUntilLive(page);
            await page.GetByLabel("Not on the list? Type your name").FillAsync(name);
            await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = $"{name}'s picks", Exact = true })).ToBeVisibleAsync();
            await WaitUntilLive(page);

            // The ballot is the ranked list with OK as an equal last choice; the no mark stays hidden (FR-016b, T297).
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {game}" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"OK: {game}" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Not for me: {game}" })).ToHaveCountAsync(0);
            await Assertions.Expect(page.GetByRole(AriaRole.Note).Filter(new() { HasText = "Help:" })).Not.ToContainTextAsync("OK or Not for me");
            await Assertions.Expect(page.GetByRole(AriaRole.Note).Filter(new() { HasText = "Help:" })).ToContainTextAsync("and OK on others");

            // The night that doesn't start as STV keeps them (a new browser: this one now remembers a name).
            page = await NewPageAsync(width, height);
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await WaitUntilLive(page);
            await page.GetByLabel("Not on the list? Type your name").FillAsync(name + "b");
            await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "OK: Pandemic" })).ToBeVisibleAsync();
        }
        finally
        {
            using var scope = app.Services.CreateScope();
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CancelAsync(night, organiser, ct);
        }
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_host_sees_the_points_for_their_own_games_and_no_one_elses(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        var page = await NewPageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + "/host-call");
        await page.GetByRole(AriaRole.Button, new() { Name = "Alex Organiser" }).ClickAsync();
        await WaitUntilLive(page);
        await ClaimStep.AnswerNoneAsync(page, app.BaseUrl);

        // Alex offers Wingspan: its points so far show on Alex's own nomination (FR-016c).
        var wingspan = page.GetByRole(AriaRole.List, new() { Name = "Your nominations" }).GetByRole(AriaRole.Listitem).Filter(new() { HasText = "Wingspan" });
        var before = Points(await wingspan.Locator("[data-points]").GetAttributeAsync("data-points"));
        await Assertions.Expect(wingspan).ToContainTextAsync("Points so far:");

        // Someone ranks Wingspan 1st: the host's view adds the night's points for 1st.
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var night = "/api" + app.NightPath;
        var joined = await http.PostAsJsonAsync(night + "/registrations", new { name = $"Wanda{width}" }, ct);
        joined.EnsureSuccessStatusCode();
        var voter = (await joined.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("id").GetGuid();
        var view = await http.GetFromJsonAsync<JsonElement>(night, ct);
        var wingspanId = view.GetProperty("offeredGames").EnumerateArray().First(g => g.GetProperty("game").GetProperty("name").GetString() == "Wingspan").GetProperty("game").GetProperty("id").GetGuid();
        (await http.PutAsJsonAsync($"{night}/ballots/{voter}", new { ranks = new[] { wingspanId }, ok = Array.Empty<Guid>(), no = Array.Empty<Guid>() }, ct)).EnsureSuccessStatusCode();
        decimal first;
        using (var scope = app.Services.CreateScope())
        {
            first = (await scope.ServiceProvider.GetRequiredService<GameKnights.Seating.Contracts.ISeatingQueries>().GetNightOpeningPointsAsync(app.CurrentNight, ct)).First;
        }

        await page.ReloadAsync();
        await WaitUntilLive(page);
        await Assertions.Expect(wingspan.Locator("[data-points]")).ToHaveAttributeAsync("data-points", (before + first).ToString(System.Globalization.CultureInfo.InvariantCulture));

        // No one else's points: the night's page shows none, to the host or anyone.
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByText("Points so far")).ToHaveCountAsync(0);
        Assert.DoesNotContain("\"points\"", await http.GetStringAsync(night, ct));
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task Picks_are_ranked_by_drag_and_by_the_arrow_keys_as_by_the_buttons(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        var name = $"Drago{width}";
        var page = await NewPageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await page.GetByLabel("Not on the list? Type your name").FillAsync(name);
        await page.GetByRole(AriaRole.Button, new() { Name = "Add me" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = $"{name}'s picks", Exact = true })).ToBeVisibleAsync();
        await WaitUntilLive(page);

        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var night = "/api" + app.NightPath;
        var view = await http.GetFromJsonAsync<JsonElement>(night, ct);
        var games = view.GetProperty("offeredGames").EnumerateArray()
            .ToDictionary(g => g.GetProperty("game").GetProperty("name").GetString()!, g => g.GetProperty("game").GetProperty("id").GetGuid());
        var (a, b, c) = ("Pandemic", games.Keys.First(n => n != "Pandemic"), games.Keys.Where(n => n != "Pandemic").Skip(1).First());
        await page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {a}", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {b}", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {c}", Exact = true }).ClickAsync();
        var ranked = page.GetByRole(AriaRole.List, new() { Name = "Your ranked picks" });
        await Assertions.Expect(ranked.Locator("li .name")).ToHaveTextAsync([a, b, c]);

        // Drag the 3rd pick's grip to the top: it becomes 1st and the others move down, as ↑ twice would.
        var grip = ranked.GetByRole(AriaRole.Button, new() { Name = $"Drag {c} to change its rank, or use the arrow keys" });
        await grip.DragToAsync(ranked.Locator("li").First, new() { TargetPosition = new() { X = 4, Y = 2 } });
        await Assertions.Expect(ranked.Locator("li .name")).ToHaveTextAsync([c, a, b]);

        // The grip takes the arrow keys too: the 1st pick goes down one.
        await ranked.GetByRole(AriaRole.Button, new() { Name = $"Drag {c} to change its rank, or use the arrow keys" }).PressAsync("ArrowDown");
        await Assertions.Expect(ranked.Locator("li .name")).ToHaveTextAsync([a, c, b]);

        // The buttons stay, and Save keeps the order.
        await Assertions.Expect(ranked.GetByRole(AriaRole.Button, new() { Name = $"Move {b} up" })).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save picks" }).ClickAsync();
        await Assertions.Expect(page.GetByText($"{name}'s picks saved.")).ToBeAttachedAsync();
        var ballot = await http.GetFromJsonAsync<JsonElement>($"{night}/ballots/{PersonId(await http.GetFromJsonAsync<JsonElement>(night, ct), name)}", ct);
        Assert.Equal([games[a], games[c], games[b]], ballot.GetProperty("ranks").EnumerateArray().Select(r => r.GetGuid()).ToList());
    }

    private static decimal Points(string? value) => decimal.Parse(value!, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A one-off night opened with STV, one game offered by an organiser, voting open.</summary>
    private async Task<(GameNightId Night, string Game)> StvNightAsync(int width, CancellationToken ct)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(50 + width % 7));
        var made = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(date, new TimeOnly(19, 0), new TimeOnly(23, 0), $"STV night {width}", null, null, TableBuilding: "Stv"), organiser, ct);
        Assert.True(made.IsSuccess, made.Refusal?.Message);
        var night = made.Value!.Id;
        var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(app.CurrentNight, ct))[0].GameId;
        var nominated = await sp.GetRequiredService<INominate>().NominateForAsync(new NominateRequest(night, offered, true, null, null), organiser, organiser, Channel.SignedIn, ct);
        Assert.True(nominated.IsSuccess, nominated.Refusal?.Message);
        // The night's phases are set up from its opened event, through the outbox.
        for (var i = 0; i < 100 && (await sp.GetRequiredService<ISelectionQueries>().GetPhasesAsync(night, ct)).Count == 0; i++)
        {
            await Task.Delay(100, ct);
        }

        var closed = await sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", organiser, ct);
        Assert.True(closed.IsSuccess, closed.Refusal?.Message);
        var game = (await sp.GetRequiredService<IGameQueries>().GetAsync(offered, ct))!.Name;
        return (night, game);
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
