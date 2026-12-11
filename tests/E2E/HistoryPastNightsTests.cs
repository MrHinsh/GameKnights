using System.Globalization;
using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The scenario's history (tests/assets/senario-democracy-01.json) becomes past nights with their published tables,
/// from the Sheet seed and from the club import alike (FR-052, board 20): one closed night per history date, each
/// with its tables, hosts and seats, and running either again adds nothing twice.
/// </summary>
[Collection(AppCollection.Name)]
public class HistoryPastNightsTests(ImportApp app) : IClassFixture<ImportApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Scenario => Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json");

    private static readonly DateOnly November30 = new(2026, 11, 30);

    /// <summary>The history nights none of whose tables names a BGG game (a party night): they come in without tables.</summary>
    private static async Task<HashSet<DateOnly>> NightsWithoutGamesAsync()
    {
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Scenario, Ct));
        return [.. json.RootElement.GetProperty("history").EnumerateArray()
            .Where(n => !n.GetProperty("tables").EnumerateArray().Any(t => t.TryGetProperty("bggId", out var id) && id.ValueKind == JsonValueKind.Number))
            .Select(n => DateOnly.Parse(n.GetProperty("date").GetString()!, CultureInfo.InvariantCulture))];
    }

    private static async Task<List<DateOnly>> HistoryDatesAsync()
    {
        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(Scenario, Ct));
        return [.. json.RootElement.GetProperty("history").EnumerateArray()
            .Select(n => DateOnly.Parse(n.GetProperty("date").GetString()!, CultureInfo.InvariantCulture))];
    }

    private static WebApplicationFactory<Program> SheetClub(string db) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", Scenario));

    /// <summary>Every past night on a history date, and how many published tables each has.</summary>
    private static async Task<Dictionary<DateOnly, List<int>>> PastNightsAsync(IServiceProvider services, IReadOnlyCollection<DateOnly> dates)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var seating = sp.GetRequiredService<SeatingScreen>();
        var found = new Dictionary<DateOnly, List<int>>();
        foreach (var n in (await sp.GetRequiredService<IGameNightQueries>().GetPastAsync(Ct)).Where(n => dates.Contains(n.Date)))
        {
            var tables = await seating.PublishedTablesAsync(n.Id, Ct);
            (found.TryGetValue(n.Date, out var l) ? l : found[n.Date] = []).Add(tables?.Count ?? 0);
        }

        return found;
    }

    /// <summary>30 November 2026 as the scenario has it: ten tables, among them these three with their hosts and seats.</summary>
    private static async Task AssertNovember30Async(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var night = Assert.Single(await sp.GetRequiredService<IRecordPastNights>().GetOnDateAsync(November30, Ct));
        Assert.Equal(GameNightStatusDto.Closed, night.Status);
        var tables = (await sp.GetRequiredService<SeatingScreen>().PublishedTablesAsync(night.Id, Ct))!;
        Assert.Equal(10, tables.Count);
        foreach (var (game, host, seats) in new[] { ("Vantage", "Willow", 4), ("Dinosaur Island", "Alex", 4), ("Keyflower", "Finn", 5) })
        {
            var t = Assert.Single(tables, t => t.GameName.StartsWith(game, StringComparison.Ordinal));
            Assert.StartsWith(host, t.HostFirstName, StringComparison.Ordinal);
            Assert.Equal(seats, t.FirstNames.Count);
        }
    }

    [Fact]
    public async Task The_sheet_seed_makes_every_history_night_a_past_night_with_its_tables_and_a_restart_adds_none()
    {
        var dates = await HistoryDatesAsync();
        var bare = await NightsWithoutGamesAsync();
        Assert.Single(bare);
        var db = Path.Combine(Path.GetTempPath(), $"bgc-history-{Guid.NewGuid():N}.db");
        await using (var first = SheetClub(db))
        {
            var past = await PastNightsAsync(first.Services, dates);
            Assert.Equal(dates.Count, past.Count);
            Assert.All(past.Values, l => Assert.Single(l));
            Assert.All(past.Where(p => !bare.Contains(p.Key)), p => Assert.True(p.Value[0] > 0, $"{p.Key} has no tables"));
            await AssertNovember30Async(first.Services);
        }

        // A second start on the same database (the club is set up, so only the history top-up runs) adds nothing.
        await using var again = SheetClub(db);
        var after = await PastNightsAsync(again.Services, dates);
        Assert.Equal(dates.Count, after.Count);
        Assert.All(after.Values, l => Assert.Single(l));
        await AssertNovember30Async(again.Services);
    }

    [Fact]
    public async Task The_import_creates_past_nights_with_tables_fills_a_night_without_tables_and_adds_nothing_twice()
    {
        var dates = await HistoryDatesAsync();
        var bare = await NightsWithoutGamesAsync();
        Assert.Single(bare);
        var file = ClubImport.Read(JsonDocument.Parse(await File.ReadAllTextAsync(Scenario, Ct)).RootElement);
        PersonId organiser;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            organiser = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).First(a => a.DisplayName == "Alex Organiser").Id;

            // A night already there on 30 November with no tables, as a series opens one: the import gives it the file's tables.
            Assert.True((await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                new PastNight(November30, new TimeOnly(18, 30), new TimeOnly(22, 30), "Test Venue", 0, []), organiser, Ct)).IsSuccess);
        }

        async Task<ImportSummaryView> ImportAsync()
        {
            using var scope = app.Services.CreateScope();
            var r = await scope.ServiceProvider.GetRequiredService<ClubImport>().ImportAsync(organiser, file, false, Ct);
            Assert.True(r.Ok, r.Message);
            return r.Value!;
        }

        static (int Added, int Skipped) Count(ImportSummaryView s, string kind) =>
            s.Counts.FirstOrDefault(c => c.Kind == kind) is { } c ? (c.Added, c.Skipped) : (0, 0);

        var first = await ImportAsync();
        Assert.Equal((dates.Count - 1, 1), Count(first, "Past nights"));
        Assert.True(Count(first, "Past tables").Added > dates.Count);
        var past = await PastNightsAsync(app.Services, dates);
        Assert.Equal(dates.Count, past.Count);
        Assert.All(past.Values, l => Assert.Single(l));
        Assert.All(past.Where(p => !bare.Contains(p.Key)), p => Assert.True(p.Value[0] > 0, $"{p.Key} has no tables"));
        await AssertNovember30Async(app.Services);

        // The same file again adds no night and no table.
        var second = await ImportAsync();
        Assert.Equal((0, dates.Count), Count(second, "Past nights"));
        Assert.Equal(0, Count(second, "Past tables").Added);
        var again = await PastNightsAsync(app.Services, dates);
        Assert.Equal(dates.Count, again.Count);
        Assert.All(again.Values, l => Assert.Single(l));
    }
}
