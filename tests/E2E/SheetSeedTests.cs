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

    private static WebApplicationFactory<Program> Seeded(string db, string usernamesFile) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Bgg:UseRecordedStub", "true")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json"))
            .UseSetting("Seed:BggUsernamesFile", usernamesFile));

    private static async Task<(GameKnights.Library.Contracts.CollectionSyncDto? Listed, GameKnights.Library.Contracts.CollectionSyncDto? Unlisted)> SyncsAsync(IServiceProvider services)
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var people = await sp.GetRequiredService<IPeopleQueries>().GetNameOnlyMembersAsync(ct);
        var sync = sp.GetRequiredService<GameKnights.Library.Contracts.ISyncMemberCollections>();
        return (await sync.GetStatusAsync(people.Single(p => p.DisplayName == "Willow Carter").Id, ct),
            await sync.GetStatusAsync(people.Single(p => p.DisplayName == "Alex Archer").Id, ct));
    }

    [Fact]
    public async Task A_listed_person_gets_their_BGG_username_and_a_queued_sync_and_nobody_else_does_even_after_a_reseed()
    {
        // A temporary file stands in for private/test-bgg-usernames.json; the username is made up and the BGG stub is the recorded one.
        var file = Path.Combine(Path.GetTempPath(), $"bgc-bgg-usernames-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(file, """{ "Willow Carter": "seed-test-user" }""", TestContext.Current.CancellationToken);
        var db = Path.Combine(Path.GetTempPath(), $"bgc-sheet-{Guid.NewGuid():N}.db");
        try
        {
            foreach (var _ in new[] { "first seed", "re-seed" })
            {
                await using var factory = Seeded(db, file);
                var (listed, unlisted) = await SyncsAsync(factory.Services);
                Assert.Equal("seed-test-user", listed?.BggUsername);
                Assert.NotNull(listed!.State);
                Assert.Null(unlisted?.BggUsername);
            }
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task A_missing_BGG_usernames_file_seeds_without_error_and_gives_nobody_a_username()
    {
        var db = Path.Combine(Path.GetTempPath(), $"bgc-sheet-{Guid.NewGuid():N}.db");
        await using var factory = Seeded(db, Path.Combine(Path.GetTempPath(), $"no-such-{Guid.NewGuid():N}.json"));
        var (listed, unlisted) = await SyncsAsync(factory.Services);
        Assert.Null(listed?.BggUsername);
        Assert.Null(unlisted?.BggUsername);
    }

    [Fact]
    public async Task The_seed_goes_through_the_club_import_so_importing_the_same_file_again_adds_nothing()
    {
        // FR-052: one importer. Whatever the seed wrote, the Import page's import finds already there.
        var ct = TestContext.Current.CancellationToken;
        var file = Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json");
        var db = Path.Combine(Path.GetTempPath(), $"bgc-sheet-{Guid.NewGuid():N}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Bgg:UseRecordedStub", "true")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", file));

        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];
        var parsed = GameKnights.Api.Screens.ClubImport.Read(await File.ReadAllTextAsync(file, ct));
        var check = await sp.GetRequiredService<GameKnights.Api.Screens.ClubImport>().ImportAsync(organiser, parsed! with { Current = null, OneOffs = null }, true, ct);

        Assert.True(check.Ok, check.Message);
        foreach (var kind in new[] { "Members", "Games", "Series", "Past nights" })
        {
            var count = Assert.Single(check.Value!.Counts, c => c.Kind == kind);
            Assert.Equal(0, count.Added);
            Assert.True(count.Skipped > 0, $"{kind}: nothing seen");
        }
    }

    [Fact]
    public async Task The_scenario_makes_one_Monday_series_owning_its_nights_and_a_one_off_outside_it()
    {
        var ct = TestContext.Current.CancellationToken;
        // The one-off is moved a week or more ahead of today, so it is always upcoming.
        var file = ScenarioFile.WithOneOffAhead(out var oneOffDate);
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
        Assert.Equal(oneOffDate, oneOff.Date);
        Assert.NotEqual(DayOfWeek.Monday, oneOff.Date.DayOfWeek);
    }
}