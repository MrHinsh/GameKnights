using System.Text.Json;
using GameKnights.Api.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Every history table the import does not bring in is named in its preview and its result, with the night it
/// belongs to ("at no time lose anything"): a table with no BGG game, a table that names nobody, and the file's
/// tables for a night that already has other published tables (which are kept, not replaced).
/// </summary>
[Collection(AppCollection.Name)]
public class HistoryLeftOutTablesTests(ImportApp app) : IClassFixture<ImportApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateOnly Kept = new(2019, 3, 4);
    private static readonly DateOnly Fresh = new(2019, 3, 11);

    private const string File = """
        {
          "club": { "name": "Imported Club", "venue": "Imported Venue", "meetingDay": "Monday", "start": "18:30", "close": "22:30",
                    "timeZone": "Europe/London", "tables": 14, "averageTableSize": 4, "selectionMode": "Democracy", "scoringMethod": "Borda",
                    "borda": { "first": 3, "second": 2, "third": 1, "ok": 0.5 }, "maxNominationsPerHost": 3, "maxRanks": 3 },
          "members": [ "Hist Amy", "Hist Ben", "Hist Cat" ],
          "games": [
            { "bggId": 5, "name": "Acquire", "minPlayers": 2, "maxPlayers": 6, "bestPlayers": 4, "playingTimeMinutes": 90, "weight": 2.49, "bggRating": 7.4 },
            { "bggId": 258779, "name": "Planet Unknown", "minPlayers": 1, "maxPlayers": 6, "bestPlayers": 4, "playingTimeMinutes": 80, "weight": 2.26, "bggRating": 7.8 }
          ],
          "history": [
            { "date": "2019-03-04", "tables": [
              { "game": "Acquire", "bggId": 5, "host": "Hist Amy", "players": [] },
              { "game": "Planet Unknown", "bggId": 258779, "host": "Hist Ben", "players": [] },
              { "game": "Acquire", "bggId": 5, "host": "Hist Cat", "players": [] } ] },
            { "date": "2019-03-11", "tables": [
              { "game": "Acquire", "bggId": 5, "host": "Hist Amy", "players": [] },
              { "game": "Random Games", "bggId": null, "host": "Hist Ben", "players": [] },
              { "game": "Planet Unknown", "bggId": 258779, "host": null, "players": [] } ] }
          ]
        }
        """;

    [Fact]
    public async Task Tables_left_out_of_the_history_are_named_by_night_in_the_preview_and_the_result()
    {
        var file = ClubImport.Read(JsonDocument.Parse(File).RootElement)!;
        PersonId organiser;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            organiser = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).First(a => a.DisplayName == "Alex Organiser").Id;
        }

        // The members and games first, so the leftover night below can name a game the import knows.
        await ImportAsync(organiser, file with { History = [] }, dry: false);

        // A leftover night on 4 March with one published table already, as a test run leaves behind.
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var night = await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                new PastNight(Kept, new TimeOnly(18, 30), new TimeOnly(22, 30), "Test Venue", 1, [organiser]), organiser, Ct);
            Assert.True(night.IsSuccess);
            var acquire = (await sp.GetRequiredService<GameKnights.Library.Contracts.IRecordGames>().FindAsync(5, Ct))!;
            Assert.True((await sp.GetRequiredService<IRecordPastTables>().RecordAsync(night.Value!.Id,
                [new PastTable(acquire.Id, organiser, 2, 6, [organiser])], organiser, Ct)).IsSuccess);
        }

        foreach (var dry in new[] { true, false })
        {
            var warnings = (await ImportAsync(organiser, file, dry)).Warnings;
            Assert.Contains(warnings, w => w.Contains("2019-03-04 already has 1 published tables", StringComparison.Ordinal)
                && w.Contains("3 tables were not added", StringComparison.Ordinal));
            Assert.Contains(warnings, w => w.Contains("1 past tables have no BGG game", StringComparison.Ordinal) && w.Contains("2019-03-11", StringComparison.Ordinal));
            Assert.Contains(warnings, w => w.Contains("1 past tables name nobody", StringComparison.Ordinal) && w.Contains("2019-03-11", StringComparison.Ordinal));
        }

        // The leftover table is kept, not replaced; the fresh night has the one table that could come in.
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var seating = sp.GetRequiredService<ISeatingQueries>();
            var nights = sp.GetRequiredService<IRecordPastNights>();
            Assert.Single((await seating.GetPublishedAsync(Assert.Single(await nights.GetOnDateAsync(Kept, Ct)).Id, Ct))!);
            Assert.Single((await seating.GetPublishedAsync(Assert.Single(await nights.GetOnDateAsync(Fresh, Ct)).Id, Ct))!);
        }
    }

    private async Task<GameKnights.Api.Client.Screens.ImportSummaryView> ImportAsync(PersonId organiser, ClubImport.ClubFile file, bool dry)
    {
        using var scope = app.Services.CreateScope();
        var r = await scope.ServiceProvider.GetRequiredService<ClubImport>().ImportAsync(organiser, file, dry, Ct);
        Assert.True(r.Ok, r.Message);
        return r.Value!;
    }
}
