using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The sheet seed (Seed:Club = Sheet, as the AppHost runs it) makes the club's people name-only members,
/// as they are before they sign up; only the organiser has an account.
/// </summary>
public class SheetSeedTests
{
    [Fact]
    public async Task Everyone_from_the_sheet_but_the_organiser_is_a_name_only_member()
    {
        var ct = TestContext.Current.CancellationToken;
        var db = Path.Combine(Path.GetTempPath(), $"bgc-sheet-{Guid.NewGuid():N}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json")));

        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organisers = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct);
        var people = sp.GetRequiredService<IPeopleQueries>();
        Assert.True((await people.GetNameOnlyMembersAsync(ct)).Count > 10);
        var accounts = (await people.GetAccountsAsync(ct)).Select(p => p.Id).ToList();
        Assert.Equal(organisers.OrderBy(p => p.Value), accounts.OrderBy(p => p.Value));
    }

    [Fact]
    public async Task The_scenario_makes_one_Monday_series_owning_its_nights_and_a_one_off_outside_it()
    {
        var ct = TestContext.Current.CancellationToken;
        var file = Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json");
        var db = Path.Combine(Path.GetTempPath(), $"bgc-sheet-{Guid.NewGuid():N}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", file));

        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var series = Assert.Single((await sp.GetRequiredService<GameKnights.GameNights.Contracts.IScheduleNights>().ListSeriesAsync(organiser, ct)).Value!);
        Assert.Equal(DayOfWeek.Monday, series.Weekday);

        var past = sp.GetRequiredService<GameKnights.GameNights.Contracts.IRecordPastNights>();
        using var json = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(file, ct));
        var first = DateOnly.Parse(json.RootElement.GetProperty("history")[0].GetProperty("date").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.All(await past.GetOnDateAsync(first, ct), n => Assert.Equal(series.Id, n.SeriesId));

        var upcoming = await sp.GetRequiredService<GameKnights.GameNights.Contracts.IGameNightQueries>().GetUpcomingAsync(ct);
        Assert.Contains(upcoming, n => n.SeriesId == series.Id && n.Date.DayOfWeek == DayOfWeek.Monday);
        var oneOff = Assert.Single(upcoming, n => n.SeriesId is null);
        Assert.Equal(new DateOnly(2026, 12, 19), oneOff.Date);
        Assert.NotEqual(DayOfWeek.Monday, oneOff.Date.DayOfWeek);
    }
}