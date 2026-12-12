using GameKnights.Api.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Membership.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The club export is complete (FR-053): it carries the active night, every library game played or not, and
/// leaves an unset meeting day and start time unset; and the club import reads it back, finding everything there.
/// </summary>
public class ClubExportRoundTripTests
{
    [Fact]
    public async Task The_export_holds_the_active_night_and_every_game_and_importing_it_back_finds_everything_there()
    {
        var ct = TestContext.Current.CancellationToken;
        var db = Path.Combine(Path.GetTempPath(), $"bgc-export-{Guid.NewGuid():N}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Bgg:UseRecordedStub", "true")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json")));

        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organiser = (await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct))[0];

        // The club has no usual weekday or start time: the export must not make one up.
        var cleared = await sp.GetRequiredService<IChangeClubSettings>().ChangeAsync(new ClubSettingsChange(ClearMeetingDay: true, ClearStartTime: true), organiser, ct);
        Assert.True(cleared.IsSuccess);

        // A past night with a nomination and a ballot, as an import of past weeks leaves it.
        var past = (await sp.GetRequiredService<IGameNightQueries>().GetPastAsync(ct)).Where(n => n.Status != GameNightStatusDto.Cancelled).OrderBy(n => n.Date).Last();
        var table = (await sp.GetRequiredService<ISeatingQueries>().GetPublishedAsync(past.Id, ct))![0];
        var voter = table.Seats[^1];
        var recorded = await sp.GetRequiredService<IRecordPastSelection>().RecordAsync(past.Id,
            [new PastNomination(table.Host, table.GameId, table.MinPlayers, table.MaxPlayers)], [new PastBallot(voter, [table.GameId], [])], organiser, false, ct);
        Assert.True(recorded.IsSuccess);

        var (file, _) = await sp.GetRequiredService<ClubExportScreen>().BuildAsync(organiser, ct);
        var night = file.History!.Single(n => n.Date == past.Date);
        Assert.NotEmpty(night.Nominations!);
        Assert.NotEmpty(night.Ballots!);
        Assert.Null(file.Club!.MeetingDay);
        Assert.Null(file.Club.Start);

        var current = Assert.IsType<ClubImport.CurrentData>(file.Current);
        Assert.NotNull(current.Date);
        Assert.NotEmpty(current.Hosts!);
        Assert.NotEmpty(current.Ballots!);
        Assert.NotEmpty(current.Registered!);

        var library = (await sp.GetRequiredService<IListClubGames>().GetAllAsync(ct)).Where(g => g.BggId is not null).Select(g => g.BggId!.Value).Distinct().ToList();
        Assert.Equal(library.Order(), file.Games!.Select(g => g.BggId).Order());
        var played = file.History!.SelectMany(n => n.Tables ?? []).Select(t => t.BggId).OfType<int>().ToHashSet();
        Assert.Contains(file.Games!, g => !played.Contains(g.BggId));
        Assert.All(file.History!, n => Assert.NotNull(n.Start));

        // Round trip: the downloaded text, read by the import, adds nothing the club does not already have.
        var back = ClubImport.Read(ClubExportScreen.ToJson(file));
        var check = await sp.GetRequiredService<ClubImport>().ImportAsync(organiser, back, true, ct);
        Assert.True(check.Ok, check.Message);
        Assert.All(check.Value!.Counts, c => Assert.True(c.Added == 0, $"{c.Kind}: {c.Added} would be added"));
        foreach (var kind in new[] { "Members", "Games", "Series", "Past nights", "Past tables", "Past nominations", "Past ballots", "This week's night", "Ballots" })
        {
            Assert.True(check.Value.Counts.Single(c => c.Kind == kind).Skipped > 0, $"{kind}: nothing found");
        }

        Assert.Equal(current.Date, check.Value.CurrentNightDate);
    }
}
