using System.Net.Http.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #55 WP4 (#115) FR-005, User Story 1: an organiser changes the club's defaults after a night opens, and the night
/// keeps its strategies. For each table building strategy, on a one-off night and on a series night: the night's
/// fixed strategy, the strategy Build tables opens with, the night's points and its selection mode are the same after
/// the change as before. Real stores on SQLite, through the host.
/// </summary>
[Trait("Category", "Integration")]
public class StrategySnapshotTests(StrategySnapshotTests.App app) : IClassFixture<StrategySnapshotTests.App>
{
    public sealed class App : ClubApp;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PersonId Organiser => app.Accounts["Alex Organiser"];

    /// <summary>What a night runs with, as Selection and Seating answer it.</summary>
    private sealed record NightStrategies(string TableBuilding, string BuildTablesOpensWith, PointsPerRank Points, PointsPerRank? NightPoints, string Mode);

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("ByHand", false, 40, DayOfWeek.Monday)]
    [InlineData("ByHand", true, 41, DayOfWeek.Monday)]
    [InlineData("Borda", false, 42, DayOfWeek.Tuesday)]
    [InlineData("Borda", true, 43, DayOfWeek.Tuesday)]
    [InlineData("Stv", false, 44, DayOfWeek.Wednesday)]
    [InlineData("Stv", true, 45, DayOfWeek.Wednesday)]
    public async Task A_change_to_the_club_defaults_after_a_night_opens_changes_none_of_its_strategies(string strategy, bool series, int inDays, DayOfWeek day)
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var defaults = (await organiser.GetFromJsonAsync<ClubDefaultsView>("/api/club/defaults", Ct))!;
        var opened = defaults with { TableBuilding = strategy, Points = new BordaWeights(3, 2, 1, 0.5m) };
        var set = await organiser.PutAsJsonAsync("/api/club/defaults", opened, Ct);
        Assert.True(set.IsSuccessStatusCode, await set.Content.ReadAsStringAsync(Ct));

        var night = series ? await OpenSeriesNightAsync(organiser, strategy, day) : await OpenOneOffNightAsync(organiser, inDays);
        await app.DeliverAsync();
        var before = await StrategiesAsync(night);
        Assert.Equal((strategy, strategy, new PointsPerRank(3, 2, 1, 0.5m)), (before.TableBuilding, before.BuildTablesOpensWith, before.Points));

        // The club's defaults change after the night opened: another strategy, other points and, where one is offered, another mode.
        var (otherStrategy, otherMode) = Others(strategy, before.Mode);
        var changed = opened with { TableBuilding = otherStrategy, SelectionMode = otherMode, Points = new BordaWeights(9, 7, 5, 1) };
        var saved = await organiser.PutAsJsonAsync("/api/club/defaults", changed, Ct);
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync(Ct));
        await app.DeliverAsync();

        Assert.Equal(before, await StrategiesAsync(night));
    }

    private (string Strategy, string Mode) Others(string strategy, string mode)
    {
        var strategies = app.Services.GetRequiredService<OptionRegistry<ITableBuildingStrategy>>().All.Select(s => s.Name);
        var modes = app.Services.GetRequiredService<OptionRegistry<ISelectionMode>>().All.Select(m => m.Name).ToList();
        return (strategies.First(s => s != strategy), modes.FirstOrDefault(m => m != mode) ?? mode);
    }

    private static async Task<GameNightId> OpenOneOffNightAsync(HttpClient organiser, int inDays)
    {
        var made = await organiser.PostAsJsonAsync("/api/game-nights", new OneOffNightRequest(
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Snapshot one-off {inDays}", null, null), Ct);
        Assert.True(made.IsSuccessStatusCode, await made.Content.ReadAsStringAsync(Ct));
        return (await made.Content.ReadFromJsonAsync<GameNightDto>(Ct))!.Id;
    }

    private async Task<GameNightId> OpenSeriesNightAsync(HttpClient organiser, string strategy, DayOfWeek day)
    {
        var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        while (first.DayOfWeek != day) { first = first.AddDays(1); }
        var made = await organiser.PostAsJsonAsync("/api/series", new SeriesRequest(
            $"Snapshot series {strategy}", day, 1, new TimeOnly(19, 0), new TimeOnly(22, 0), null, null, first, null, null,
            SelectionMode: null, TableBuilding: strategy), Ct);
        Assert.True(made.IsSuccessStatusCode, await made.Content.ReadAsStringAsync(Ct));
        var id = (await made.Content.ReadFromJsonAsync<GameNightSeriesDto>(Ct))!.Id;
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IOpenNextNights>().OpenDueAsync(Ct);
        var upcoming = await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct);
        return upcoming.Single(n => n.SeriesId == id).Id;
    }

    private async Task<NightStrategies> StrategiesAsync(GameNightId night)
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        var voters = await arrange.GetVotersAsync(night, Organiser, Ct);
        Assert.True(voters.IsSuccess, voters.Refusal?.Message);
        var draft = await arrange.GetDraftAsync(night, Organiser, Ct);
        Assert.True(draft.IsSuccess, draft.Refusal?.Message);
        return new NightStrategies(
            await sp.GetRequiredService<ISeatingQueries>().GetNightTableBuildingAsync(night, Ct),
            voters.Value!.DefaultStrategy,
            voters.Value.Points,
            draft.Value!.NightPoints,
            (await sp.GetRequiredService<ISelectionQueries>().GetNightSettingsAsync(night, Ct)).Mode);
    }
}
