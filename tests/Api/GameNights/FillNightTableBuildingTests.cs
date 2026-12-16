using GameKnights.GameNights.Application;
using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>
/// #55 WP1, Story 2 (FR-004a, FR-008; research.md R3): the upgrade fills an open night's empty strategy with the
/// club's value as it is then, read once; a stored strategy, and a closed night, are left alone; a second run
/// changes nothing.
/// </summary>
public sealed class FillNightTableBuildingTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<GameNightId> OpenAsync(int inDays, string? strategy)
    {
        using var scope = app.Services.CreateScope();
        var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
            new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Fill {inDays}", null, null), app.Alex, Ct);
        Assert.True(opened.IsSuccess, opened.Refusal?.Message);
        var db = scope.ServiceProvider.GetRequiredService<GameNightsDbContext>();
        var night = await db.GameNights.SingleAsync(n => n.Id == opened.Value!.Id, Ct);
        db.Entry(night).Property(n => n.TableBuilding).CurrentValue = strategy;
        await db.SaveChangesAsync(Ct);
        return night.Id;
    }

    private async Task ChangeAsync(GameNightId id, Action<GameNightsDbContext, GameNight> change)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GameNightsDbContext>();
        change(db, await db.GameNights.SingleAsync(n => n.Id == id, Ct));
        await db.SaveChangesAsync(Ct);
    }

    private async Task<string?> StrategyAsync(GameNightId id)
    {
        using var scope = app.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IGameNightQueries>().GetAsync(id, Ct))!.TableBuilding;
    }

    private async Task RunAsync()
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetServices<IUpgradeStep>().OfType<FillNightTableBuilding>().Single().RunAsync(Ct);
    }

    [Fact]
    public async Task Open_nights_with_no_strategy_take_the_clubs_and_nothing_else_changes()
    {
        using (var scope = app.Services.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<IChangeClubSettings>().ChangeAsync(new ClubSettingsChange(TableBuilding: "Borda"), app.Alex, Ct)).IsSuccess);
        }

        var empty = await OpenAsync(60, null);
        var pastButOpen = await OpenAsync(61, null);
        await ChangeAsync(pastButOpen, (db, n) => db.Entry(n).Property(x => x.Date).CurrentValue = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3));
        var own = await OpenAsync(62, "ByHand");
        var closed = await OpenAsync(63, null);
        await ChangeAsync(closed, (_, n) => n.Close());
        var cancelled = await OpenAsync(64, null);
        await ChangeAsync(cancelled, (_, n) => n.Cancel());

        await RunAsync();

        Assert.Equal("Borda", await StrategyAsync(empty));
        Assert.Equal("Borda", await StrategyAsync(pastButOpen));
        Assert.Equal("ByHand", await StrategyAsync(own));
        Assert.Null(await StrategyAsync(closed));
        Assert.Null(await StrategyAsync(cancelled));

        // A second run, after the club changed, changes nothing.
        using (var scope = app.Services.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<IChangeClubSettings>().ChangeAsync(new ClubSettingsChange(TableBuilding: "ByHand"), app.Alex, Ct)).IsSuccess);
        }

        await RunAsync();
        Assert.Equal("Borda", await StrategyAsync(empty));
        Assert.Equal("Borda", await StrategyAsync(pastButOpen));
        Assert.Equal("ByHand", await StrategyAsync(own));
        Assert.Null(await StrategyAsync(closed));
    }

    [Fact]
    public void The_step_writes_only_through_GameNights_and_reads_the_club_only_through_Membership_queries()
    {
        var needs = typeof(FillNightTableBuilding).GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToList();
        Assert.Equal([typeof(IGameNightRepository), typeof(IMembershipQueries)], needs);
    }
}
