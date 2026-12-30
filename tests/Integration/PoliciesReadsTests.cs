using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.GameNights.Data;
using GameKnights.Membership.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>The club with every query of GameNights' kept.</summary>
public sealed class PoliciesClub : ClubApp
{
    public CommandLog Nights { get; } = new();

    protected override void ConfigureServices(IServiceCollection services) =>
        services.ConfigureDbContext<GameNightsDbContext>(o => o.AddInterceptors(Nights));
}

/// <summary>#45: reading a series' or a night's policies says which it is; the answer to a change doesn't, and reads nothing to say it.</summary>
public sealed class PoliciesReadsTests(PoliciesClub app) : IClassFixture<PoliciesClub>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Saving_a_series_policies_reads_no_series_name()
    {
        var organiser = await OrganiserAsync();
        var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(40);
        using var made = await organiser.PostAsJsonAsync("/api/series", new { name = "Heavy games", weekday = first.DayOfWeek, everyWeeks = 1, startTime = "19:00", closingTime = "22:00", firstNight = first }, Ct);
        Assert.True(made.IsSuccessStatusCode, await made.Content.ReadAsStringAsync(Ct));
        var path = $"/api/series/{(await made.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid()}/policies";

        var read = await organiser.GetFromJsonAsync<JsonElement>(path, Ct);
        Assert.Equal("Heavy games", read.GetProperty("seriesName").GetString());

        var (saved, queries) = await SaveAsync(organiser, path, read);
        Assert.Empty(queries);
        Assert.False(saved.TryGetProperty("seriesName", out _));
    }

    [Theory]
    [InlineData("policies")]
    [InlineData("seating/placement-rules")]
    public async Task Saving_a_nights_policies_reads_the_night_only_to_check_it(string address)
    {
        var organiser = await OrganiserAsync();
        var path = $"/api/game-nights/{app.Night.Value}/{address}";

        var read = await organiser.GetFromJsonAsync<JsonElement>(path, Ct);
        Assert.True(read.TryGetProperty("nightDate", out _));

        var (saved, queries) = await SaveAsync(organiser, path, read);
        Assert.Single(queries);
        Assert.False(saved.TryGetProperty("nightDate", out _));
    }

    [Fact]
    public async Task Returning_a_night_to_the_clubs_policies_reads_the_night_only_to_check_it()
    {
        var organiser = await OrganiserAsync();
        var (cleared, queries) = await ChangeAsync(() => organiser.DeleteAsync(new Uri($"/api/game-nights/{app.Night.Value}/seating/placement-rules", UriKind.Relative), Ct));
        Assert.Single(queries);
        Assert.False(cleared.TryGetProperty("nightDate", out _));
    }

    private async Task<HttpClient> OrganiserAsync()
    {
        using var scope = app.Services.CreateScope();
        var organiser = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(Ct))[0];
        return await app.SignedInAsync(app.Accounts.Single(a => a.Value == organiser).Key);
    }

    /// <summary>Saves the policies as they are.</summary>
    private Task<(JsonElement Answer, IReadOnlyList<CommandLog.Query> Queries)> SaveAsync(HttpClient organiser, string path, JsonElement read) =>
        ChangeAsync(() => organiser.PutAsJsonAsync(path, new
        {
            rules = read.GetProperty("rules").EnumerateArray().Select(r => new { name = r.GetProperty("name").GetString(), on = r.GetProperty("on").GetBoolean() }),
        }, Ct));

    private async Task<(JsonElement Answer, IReadOnlyList<CommandLog.Query> Queries)> ChangeAsync(Func<Task<HttpResponseMessage>> change)
    {
        app.Nights.Clear();
        app.Nights.Recording = true;
        using var answer = await change();
        app.Nights.Recording = false;
        Assert.True(answer.IsSuccessStatusCode, $"{(int)answer.StatusCode}");
        return (await answer.Content.ReadFromJsonAsync<JsonElement>(Ct), app.Nights.Queries);
    }
}
