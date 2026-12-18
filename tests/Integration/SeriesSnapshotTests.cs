using System.Net.Http.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Selection.Application;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #56, FR-003, constitution X: a series opens its next night with its own options for each slot, kept on the night
/// (its selection mode and its table building strategy), and the night's Selection settings are snapshotted when it
/// opens. Changing the club's defaults afterwards changes neither. Real stores on SQLite, through the host.
/// </summary>
[Trait("Category", "Integration")]
public class SeriesSnapshotTests(SeriesSnapshotTests.App app) : IClassFixture<SeriesSnapshotTests.App>
{
    public sealed class App : ClubApp;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SeriesRequest Series(string name, DayOfWeek day, string selectionMode, string tableBuilding) =>
        new(name, day, 1, new TimeOnly(19, 0), new TimeOnly(22, 0), null, null,
            Next(day), null, null, SelectionMode: selectionMode, TableBuilding: tableBuilding);

    private static DateOnly Next(DayOfWeek day)
    {
        var d = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        while (d.DayOfWeek != day) { d = d.AddDays(1); }
        return d;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Two_series_each_open_their_next_night_with_their_own_options_and_later_club_changes_touch_neither()
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var borda = await organiser.PostAsJsonAsync("/api/series", Series("Snapshot Borda", DayOfWeek.Monday, "Democracy", "Borda"), Ct);
        Assert.True(borda.IsSuccessStatusCode, await borda.Content.ReadAsStringAsync(Ct));
        var stv = await organiser.PostAsJsonAsync("/api/series", Series("Snapshot STV", DayOfWeek.Thursday, "Democracy", "Stv"), Ct);
        Assert.True(stv.IsSuccessStatusCode, await stv.Content.ReadAsStringAsync(Ct));
        var bordaId = (await borda.Content.ReadFromJsonAsync<GameNightSeriesDto>(Ct))!.Id;
        var stvId = (await stv.Content.ReadFromJsonAsync<GameNightSeriesDto>(Ct))!.Id;

        using (var scope = app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IOpenNextNights>().OpenDueAsync(Ct);
        }

        await app.DeliverAsync();
        var (bordaNight, stvNight) = await NightsAsync(bordaId, stvId);
        Assert.Equal(("Democracy", "Borda"), (bordaNight.SelectionMode, bordaNight.TableBuilding));
        Assert.Equal(("Democracy", "Stv"), (stvNight.SelectionMode, stvNight.TableBuilding));
        var bordaPoints = await PointsAsync(bordaNight.Id);
        var stvPoints = await PointsAsync(stvNight.Id);

        // The club's defaults change afterwards: another table building strategy and other points.
        var defaults = (await organiser.GetFromJsonAsync<ClubDefaultsView>("/api/club/defaults", Ct))!;
        var changed = defaults with
        {
            TableBuilding = defaults.TableBuilding == "Stv" ? "Borda" : "Stv",
            Points = new BordaWeights(9, 7, 5, 1),
        };
        var saved = await organiser.PutAsJsonAsync("/api/club/defaults", changed, Ct);
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync(Ct));
        await app.DeliverAsync();

        var (bordaAfter, stvAfter) = await NightsAsync(bordaId, stvId);
        Assert.Equal(("Democracy", "Borda"), (bordaAfter.SelectionMode, bordaAfter.TableBuilding));
        Assert.Equal(("Democracy", "Stv"), (stvAfter.SelectionMode, stvAfter.TableBuilding));
        Assert.Equal(bordaPoints, await PointsAsync(bordaNight.Id));
        Assert.Equal(stvPoints, await PointsAsync(stvNight.Id));
    }

    private async Task<(GameNightDto Borda, GameNightDto Stv)> NightsAsync(Guid bordaSeries, Guid stvSeries)
    {
        using var scope = app.Services.CreateScope();
        var upcoming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct);
        return (upcoming.Single(n => n.SeriesId == bordaSeries), upcoming.Single(n => n.SeriesId == stvSeries));
    }

    private async Task<(string Mode, decimal? First, decimal? Second, decimal? Third, decimal? Ok)> PointsAsync(GameKnights.SharedKernel.GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        // Read what was stored when the night opened; never take one here, or a missing snapshot would go unnoticed.
        var s = await scope.ServiceProvider.GetRequiredService<ISelectionRepository>().GetNightSettingsAsync(night, Ct);
        Assert.NotNull(s);
        // Since #117 a new night's points are Seating's, so Selection's copy is empty; either way it must not change.
        return (s.Mode, s.PointsFirst, s.PointsSecond, s.PointsThird, s.PointsOk);
    }
}
