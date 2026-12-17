using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.GameNights.Domain;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;
using GameKnights.Workers.Dispatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Seating;

/// <summary>
/// #55 WP1, Story 2 (FR-004b, FR-008; research.md R4): the upgrade gives every open night, whatever its date, with no
/// policy list of its own its series' (else the club's) list as it is then, with each policy's settings; a night
/// with its own list, and a closed night, are left alone; a second run changes nothing.
/// </summary>
public sealed class FreezeOpenNightPoliciesTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<GameNightId> OldNightAsync(int inDays, Action<GameNightsDbContext, GameNight>? change = null)
    {
        GameNightId id;
        using (var scope = app.Services.CreateScope())
        {
            var opened = await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Freeze {inDays}", null, null), app.Alex, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            id = opened.Value!.Id;
            if (change is not null)
            {
                var db = scope.ServiceProvider.GetRequiredService<GameNightsDbContext>();
                change(db, await db.GameNights.SingleAsync(n => n.Id == id, Ct));
                await db.SaveChangesAsync(Ct);
            }
        }

        // Opened before nights froze their policies: no list of its own.
        await app.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        await SetAsync(PolicyLevels.NightKey(id), null);
        return id;
    }

    private async Task SetAsync(string key, string? value)
    {
        using var scope = app.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IPlacementSettingsRepository>();
        await repo.SetAsync(key, value, Ct);
        await repo.SaveAsync(Ct);
    }

    private async Task<IReadOnlyDictionary<string, string>> StoredAsync()
    {
        using var scope = app.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPlacementSettingsRepository>().GetAllAsync(Ct);
    }

    private async Task RunAsync()
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetServices<IUpgradeStep>().OfType<FreezeOpenNightPolicies>().Single().RunAsync(Ct);
    }

    [Fact]
    public async Task Open_nights_with_no_list_get_their_series_or_the_clubs_and_nothing_else_changes()
    {
        var series = Guid.NewGuid();
        var openedIn = Guid.NewGuid();
        await SetAsync(PolicyLevels.ClubKey, """[{"name":"KeepApart","on":true},{"name":"NewcomersOffHeavyGames","on":true}]""");
        await SetAsync("rule:NewcomersOffHeavyGames:settings", """{"weightLimit":2.5}""");
        await SetAsync(PolicyLevels.SeriesKey(series), """[{"name":"NeedsATeachAtTeachingTables","on":true}]""");
        await SetAsync(PolicyLevels.SeriesKey(openedIn), """[{"name":"KeepApart","on":false}]""");

        var inSeries = await OldNightAsync(80, (db, n) => db.Entry(n).Property(x => x.SeriesId).CurrentValue = series);
        var seriesStoredBySeating = await OldNightAsync(81);
        await SetAsync(PolicyLevels.NightSeriesKey(seriesStoredBySeating), openedIn.ToString());
        var oneOff = await OldNightAsync(82);
        var pastButOpen = await OldNightAsync(83, (db, n) => db.Entry(n).Property(x => x.Date).CurrentValue = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2));
        var own = await OldNightAsync(84);
        await SetAsync(PolicyLevels.NightKey(own), """[{"name":"KeepApart","on":false}]""");
        var closed = await OldNightAsync(85, (_, n) => n.Close());

        await RunAsync();

        var stored = await StoredAsync();
        static List<PlacementRuleChoice> List(string text) =>
            System.Text.Json.JsonSerializer.Deserialize<List<PlacementRuleChoice>>(text, Json)!;
        List<PlacementRuleChoice> clubFrozen = [new("KeepApart", true), new("NewcomersOffHeavyGames", true, """{"weightLimit":2.5}""")];
        Assert.Equal([new PlacementRuleChoice("NeedsATeachAtTeachingTables", true)], List(stored[PolicyLevels.NightKey(inSeries)]));
        Assert.Equal([new PlacementRuleChoice("KeepApart", false)], List(stored[PolicyLevels.NightKey(seriesStoredBySeating)]));
        Assert.Equal(clubFrozen, List(stored[PolicyLevels.NightKey(oneOff)]));
        Assert.Equal(clubFrozen, List(stored[PolicyLevels.NightKey(pastButOpen)]));
        Assert.Equal([new PlacementRuleChoice("KeepApart", false)], List(stored[PolicyLevels.NightKey(own)]));
        Assert.False(stored.ContainsKey(PolicyLevels.NightKey(closed)));
        // The series a night belongs to is recorded too, as when a night opens.
        Assert.Equal(series.ToString(), stored[PolicyLevels.NightSeriesKey(inSeries)]);

        // The club changes, then a second run: nothing changes.
        await SetAsync(PolicyLevels.ClubKey, """[{"name":"NeedsATeachAtTeachingTables","on":true}]""");
        var before = (await StoredAsync()).ToDictionary();
        await RunAsync();
        Assert.Equal(before, (await StoredAsync()).ToDictionary());
    }

    [Fact]
    public void The_step_reads_nights_through_GameNights_queries_and_writes_only_Seatings_data()
    {
        var needs = typeof(FreezeOpenNightPolicies).GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToList();
        Assert.Equal([typeof(IGameNightQueries), typeof(IPlacementSettingsRepository)], needs);
    }
}
