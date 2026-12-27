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
/// saved as you go. On its own sample club, at both sizes.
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
        await JoinStep.AddNameAndPickAsync(page, name);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
        await WaitUntilLive(page);

        // Pandemic is picked: its teach question shows at once, and is answered; both save as you go.
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Pandemic" }).ClickAsync();
        var question = page.GetByRole(AriaRole.Group, new() { Name = "Do you know Pandemic?" });
        await question.GetByRole(AriaRole.Button, new() { Name = "I need a teach" }).ClickAsync();
        await Assertions.Expect(question.GetByRole(AriaRole.Button, new() { Name = "I need a teach" })).ToHaveAttributeAsync("aria-pressed", "true");
        await JoinStep.SavedAndBackAsync(page);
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
        await Assertions.Expect(page.GetByRole(AriaRole.Group, new() { Name = "Do you know Pandemic?" }).GetByRole(AriaRole.Button, new() { Name = "I need a teach" }))
            .ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {other}", Exact = true }).ClickAsync();
        await JoinStep.SavedAndBackAsync(page);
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
            await JoinStep.AddNameAndPickAsync(page, name);
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
            await WaitUntilLive(page);

            // The ballot is the ranked list with OK as an equal last choice; the no mark stays hidden (FR-016b, T297).
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Pick: {game}" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"OK: {game}" })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = $"Not for me: {game}" })).ToHaveCountAsync(0);

            // The night that doesn't start as STV keeps them (a new browser: this one now remembers a name).
            page = await NewPageAsync(width, height);
            await page.GotoAsync(app.BaseUrl + app.NightPath);
            await WaitUntilLive(page);
            await JoinStep.AddNameAndPickAsync(page, name + "b");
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
        // This browser is Wanda's: each person changes only their own picks (FR-305-9).
        await http.GetAsync(TeachAnswerJourneyTests.Remember(app.NightPath, voter), ct);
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
    public async Task Picks_are_put_in_order_with_the_arrow_buttons_and_saved_as_you_go(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        var name = $"Drago{width}";
        var page = await NewPageAsync(width, height);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await JoinStep.AddNameAndPickAsync(page, name);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1, NameRegex = new System.Text.RegularExpressions.Regex("^My picks") })).ToBeVisibleAsync();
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
        await Assertions.Expect(ranked.Locator("li .mp-rank-name")).ToHaveTextAsync([a, b, c]);

        // ↑ twice takes the 3rd pick to the top; ↓ moves it down one (MyPicks.html: reorder with ↑ ↓).
        await ranked.GetByRole(AriaRole.Button, new() { Name = $"Move {c} up" }).ClickAsync();
        await ranked.GetByRole(AriaRole.Button, new() { Name = $"Move {c} up" }).ClickAsync();
        await Assertions.Expect(ranked.Locator("li .mp-rank-name")).ToHaveTextAsync([c, a, b]);
        await ranked.GetByRole(AriaRole.Button, new() { Name = $"Move {c} down" }).ClickAsync();
        await Assertions.Expect(ranked.Locator("li .mp-rank-name")).ToHaveTextAsync([a, c, b]);

        // Saved as you go, in that order.
        await JoinStep.SavedAndBackAsync(page);
        await Assertions.Expect(page.GetByText($"{name}'s picks saved.")).ToBeAttachedAsync();
        var ballot = await http.GetFromJsonAsync<JsonElement>($"{night}/ballots/{PersonId(await http.GetFromJsonAsync<JsonElement>(night, ct), name)}", ct);
        Assert.Equal([games[a], games[c], games[b]], ballot.GetProperty("ranks").EnumerateArray().Select(r => r.GetGuid()).ToList());
    }

    [Fact]
    public async Task A_change_not_saved_yet_never_says_Saved()
    {
        var ct = TestContext.Current.CancellationToken;
        const string name = "Unhurried";
        var page = await NewPageAsync(1280, 900);
        await page.GotoAsync(app.BaseUrl + app.NightPath);
        await WaitUntilLive(page);
        await JoinStep.AddNameAndPickAsync(page, name);
        await WaitUntilLive(page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Pick: Pandemic", Exact = true }).ClickAsync();
        var status = page.Locator(".sr-status");
        await Assertions.Expect(status).ToHaveTextAsync("Saved");

        // The next change first reads the ballot again, and that answer is slow.
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var night = "/api" + app.NightPath;
        var ballot = $"{night}/ballots/{PersonId(await http.GetFromJsonAsync<JsonElement>(night, ct), name)}";
        var held = app.Answers.Next(Uri.UnescapeDataString(ballot));
        await page.GetByRole(AriaRole.Button, new() { Name = "Remove: Pandemic", Exact = true }).ClickAsync();
        await held.WorkedOut;
        await Assertions.Expect(status).ToHaveTextAsync("Saving…");

        held.Deliver();
        await Assertions.Expect(status).ToHaveTextAsync("Saved");
        Assert.Empty((await http.GetFromJsonAsync<JsonElement>(ballot, ct)).GetProperty("ranks").EnumerateArray());
    }

    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task My_picks_for_someone_elses_name_refuses_before_any_sign_up(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        PersonId other;
        using (var scope = app.Services.CreateScope())
        {
            var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
            var added = await scope.ServiceProvider.GetRequiredService<GameKnights.People.Contracts.IAddNameOnlyMember>()
                .AddAsync($"Notmine{width}", organiser, Channel.SignedIn, ct);
            Assert.True(added.IsSuccess, added.Refusal?.Message);
            other = added.Value!.Id;
        }

        // A browser that remembers no name opens My picks with that name-only person's id in the address.
        var page = await NewPageAsync(width, height);
        await page.GotoAsync($"{app.BaseUrl}{app.NightPath}/picks/{other.Value}");
        await WaitUntilLive(page);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("You can only change your own picks.");
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Pick: Pandemic" })).ToHaveCountAsync(0);

        // Nobody was signed up: the night still doesn't list them.
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var view = await http.GetFromJsonAsync<JsonElement>("/api" + app.NightPath, ct);
        Assert.DoesNotContain(view.GetProperty("registeredPeople").EnumerateArray(), p => p.GetProperty("id").GetGuid() == other.Value);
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
