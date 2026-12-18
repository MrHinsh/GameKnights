using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.GameNights.Domain;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;
using GameKnights.Workers.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Seating;

/// <summary>
/// #55 WP1 Story 2 (FR-004a), moved to Seating by #117 (FR-008): the upgrade fixes Seating's strategy for an open
/// night that has none, from GameNights' stored one, else Seating's default as it is then; a fixed strategy, and a
/// closed or cancelled night, are left alone; a second run changes nothing.
/// </summary>
public sealed class FillNightTableBuildingTests(ApiApp app) : IClassFixture<ApiApp>
{
    private const string Step = "GameKnights.Seating.Application.FillNightTableBuilding";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Key(GameNightId night) => $"night:{night.Value}:table-building";

    /// <summary>A night as one opened before #117 left it: GameNights' strategy as given, none fixed by Seating.</summary>
    private async Task<GameNightId> OpenAsync(int inDays, string? strategy)
    {
        using var scope = app.Services.CreateScope();
        var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Fill {inDays}", null, null), app.Alex, Ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        var db = scope.ServiceProvider.GetRequiredService<GameNightsDbContext>();
        var night = await db.GameNights.SingleAsync(n => n.Id == opened.Value!.Id, Ct);
        db.Entry(night).Property(n => n.TableBuilding).CurrentValue = strategy;
        await db.SaveChangesAsync(Ct);
        var repo = scope.ServiceProvider.GetRequiredService<IPlacementSettingsRepository>();
        await repo.SetAsync(Key(night.Id), null, Ct);
        await repo.SaveAsync(Ct);
        return night.Id;
    }

    private async Task ChangeAsync(GameNightId id, Action<GameNightsDbContext, GameNight> change)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameNightsDbContext>();
        change(db, await db.GameNights.SingleAsync(n => n.Id == id, Ct));
        await db.SaveChangesAsync(Ct);
    }

    /// <summary>The strategy Seating has fixed for the night; null when none.</summary>
    private async Task<string?> FixedAsync(GameNightId id)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IPlacementSettingsRepository>().GetAllAsync(Ct)).GetValueOrDefault(Key(id));
    }

    private async Task SetDefaultAsync(string strategy)
    {
        using var scope = app.Services.CreateScope();
        var defaults = await scope.ServiceProvider.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct);
        Assert.True((await scope.ServiceProvider.GetRequiredService<ISetClubTableBuildingDefaults>().SetAsync(defaults with { TableBuilding = strategy }, app.Alex, Ct)).IsSuccess);
    }

    private async Task RunAsync()
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetServices<IUpgradeStep>().Single(s => s.GetType().FullName == Step).RunAsync(Ct);
    }

    [Fact]
    public async Task Open_nights_with_no_fixed_strategy_take_GameNights_one_else_the_default_and_nothing_else_changes()
    {
        await SetDefaultAsync("Borda");
        var empty = await OpenAsync(60, null);
        var pastButOpen = await OpenAsync(61, null);
        await ChangeAsync(pastButOpen, (db, n) => db.Entry(n).Property(x => x.Date).CurrentValue = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3));
        var own = await OpenAsync(62, "ByHand");
        var closed = await OpenAsync(63, null);
        await ChangeAsync(closed, (_, n) => n.Close());
        var cancelled = await OpenAsync(64, null);
        await ChangeAsync(cancelled, (_, n) => n.Cancel());

        await RunAsync();

        Assert.Equal("Borda", await FixedAsync(empty));
        Assert.Equal("Borda", await FixedAsync(pastButOpen));
        Assert.Equal("ByHand", await FixedAsync(own));
        Assert.Null(await FixedAsync(closed));
        Assert.Null(await FixedAsync(cancelled));

        // A second run, after the club's default changed, changes nothing.
        await SetDefaultAsync("ByHand");
        await RunAsync();
        Assert.Equal("Borda", await FixedAsync(empty));
        Assert.Equal("Borda", await FixedAsync(pastButOpen));
        Assert.Equal("ByHand", await FixedAsync(own));
        Assert.Null(await FixedAsync(closed));
    }

    [Fact]
    public void The_step_writes_only_Seatings_data_and_reads_nights_only_through_GameNights_queries()
    {
        var step = typeof(IPlacementSettingsRepository).Assembly.GetType(Step)!;
        var needs = step.GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToList();
        Assert.Equal([typeof(IPlacementSettingsRepository), typeof(IGameNightQueries)], needs);
    }
}
