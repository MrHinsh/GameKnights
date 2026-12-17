using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #55 WP1 (SC-002): on data holding open nights of every kind, both upgrade steps leave each night resolving to the
/// same strategy and policy list as before; no night row goes, no stored value is lost or changed, only the empty
/// ones are filled, and a second run changes nothing.
/// </summary>
public sealed class NightSnapshotUpgradeTests : IAsyncLifetime
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"snapshot-upgrade-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;
    private PersonId _organiser;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={_file}")
            .UseSetting("Backups:Folder", _file + ".backups")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", "Warning"));
        using var scope = _factory.Services.CreateScope();
        _organiser = (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _file, _file + "-wal", _file + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_file + ".backups")) Directory.Delete(_file + ".backups", true); } catch (IOException) { }
    }

    private async Task<T> UseAsync<T>(Func<IServiceProvider, Task<T>> use)
    {
        using var scope = _factory.Services.CreateScope();
        return await use(scope.ServiceProvider);
    }

    private Task<int> SetAsync(string key, string? value) => UseAsync(async sp =>
    {
        var repo = sp.GetRequiredService<IPlacementSettingsRepository>();
        await repo.SetAsync(key, value, Ct);
        await repo.SaveAsync(Ct);
        return 0;
    });

    /// <summary>A night as one opened before #55 left it: its strategy as given (null for none) and no policy list of its own.</summary>
    private async Task<GameNightId> OldNightAsync(int inDays, string? strategy, Action<GameNightsDbContext, GameNight>? change = null)
    {
        var id = await UseAsync(async sp =>
        {
            var opened = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                new OneOffNightRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(inDays), new TimeOnly(19, 0), null, $"Old {inDays}", null, null), _organiser, Ct);
            Assert.True(opened.IsSuccess, opened.Refusal?.Message);
            var db = sp.GetRequiredService<GameNightsDbContext>();
            var night = await db.GameNights.SingleAsync(n => n.Id == opened.Value!.Id, Ct);
            db.Entry(night).Property(n => n.TableBuilding).CurrentValue = strategy;
            change?.Invoke(db, night);
            await db.SaveChangesAsync(Ct);
            return night.Id;
        });
        await _factory.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);
        await SetAsync(PolicyLevels.NightKey(id), null);
        // Nor a strategy fixed by Seating (#117).
        await SetAsync($"night:{id.Value}:table-building", null);
        return id;
    }

    /// <summary>What a night resolves to: before the upgrade, as the code before #55 did (its own strategy, else the club's).</summary>
    private Task<(string Strategy, string Policies)> ResolveAsync(GameNightId night, bool oldRule) => UseAsync(async sp =>
    {
        var stored = (await sp.GetRequiredService<IGameNightQueries>().GetAsync(night, Ct))!.TableBuilding;
        var strategy = oldRule && stored is null
            ? (await sp.GetRequiredService<GameKnights.Seating.Contracts.ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct)).TableBuilding
            : (await sp.GetRequiredService<IArrangeSeating>().GetVotersAsync(night, _organiser, Ct)).Value!.DefaultStrategy;
        var policies = string.Join("; ", (await sp.GetRequiredService<IManagePlacementRules>().GetNightAsync(night, _organiser, Ct)).Value!
            .OrderBy(r => r.Order).Select(r => $"{r.Name} {r.On} {r.Order} {r.Settings}"));
        return (strategy, policies);
    });

    private Task<(int Nights, Dictionary<string, string> Keys)> CountsAsync() => UseAsync(async sp =>
        (await sp.GetRequiredService<GameNightsDbContext>().GameNights.CountAsync(Ct),
         (await sp.GetRequiredService<IPlacementSettingsRepository>().GetAllAsync(Ct)).ToDictionary()));

    private async Task UpgradeAsync()
    {
        foreach (var step in new[] { "GameKnights.Seating.Application.FillNightTableBuilding", typeof(FreezeOpenNightPolicies).FullName })
        {
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetServices<IUpgradeStep>().Single(s => s.GetType().FullName == step).RunAsync(Ct);
        }
    }

    [Fact]
    public async Task Every_open_night_resolves_the_same_before_and_after_and_a_second_run_changes_nothing()
    {
        await UseAsync(async sp => (await sp.GetRequiredService<GameKnights.Seating.Contracts.ISetClubTableBuildingDefaults>().SetAsync(GameKnights.Seating.Contracts.ClubTableBuildingDefaults.Unset with { TableBuilding = "Borda" }, _organiser, Ct)).Value);
        var series = Guid.NewGuid();
        await SetAsync(PolicyLevels.ClubKey, """[{"name":"KeepApart","on":true},{"name":"NewcomersOffHeavyGames","on":true}]""");
        await SetAsync("rule:NewcomersOffHeavyGames:settings", """{"weightLimit":2.5}""");
        await SetAsync(PolicyLevels.SeriesKey(series), """[{"name":"NeedsATeachAtTeachingTables","on":true}]""");

        var ownStrategy = await OldNightAsync(90, "ByHand");
        var noStrategy = await OldNightAsync(91, null);
        var ownList = await OldNightAsync(92, null);
        await SetAsync(PolicyLevels.NightKey(ownList), """[{"name":"KeepApart","on":false}]""");
        var inSeries = await OldNightAsync(93, null, (db, n) => db.Entry(n).Property(x => x.SeriesId).CurrentValue = series);
        // Seating recorded the series when the night opened (RecordNightSeries).
        await SetAsync(PolicyLevels.NightSeriesKey(inSeries), series.ToString());
        var oneOff = await OldNightAsync(94, null);
        var closed = await OldNightAsync(95, null, (_, n) => n.Close());
        GameNightId[] open = [ownStrategy, noStrategy, ownList, inSeries, oneOff];

        var before = new Dictionary<GameNightId, (string, string)>();
        foreach (var night in open)
        {
            before[night] = await ResolveAsync(night, oldRule: true);
        }

        var (nightsBefore, keysBefore) = await CountsAsync();
        await UpgradeAsync();

        foreach (var night in open)
        {
            Assert.Equal(before[night], await ResolveAsync(night, oldRule: false));
        }

        var (nightsAfter, keysAfter) = await CountsAsync();
        Assert.Equal(nightsBefore, nightsAfter);
        // No stored value is lost or changed; only empty ones are filled: one list for each open night without one.
        Assert.All(keysBefore, kv => Assert.Equal(kv.Value, keysAfter[kv.Key]));
        var added = keysAfter.Keys.Except(keysBefore.Keys).ToList();
        Assert.Contains(PolicyLevels.NightKey(noStrategy), added);
        Assert.Contains(PolicyLevels.NightKey(inSeries), added);
        Assert.Contains(PolicyLevels.NightKey(oneOff), added);
        Assert.DoesNotContain(PolicyLevels.NightKey(closed), added);
        // and Seating's own strategy (and the points it reads) for each open night it had none for (#117, FR-008).
        Assert.Contains($"night:{noStrategy.Value}:table-building", added);
        Assert.DoesNotContain($"night:{closed.Value}:table-building", added);
        Assert.All(added, k => Assert.Matches("^night:.*:(rules|table-building|points)$", k));
        Assert.Null(await UseAsync(async sp => (await sp.GetRequiredService<IGameNightQueries>().GetAsync(closed, Ct))!.TableBuilding));

        // A second run changes nothing.
        await UpgradeAsync();
        var (nightsAgain, keysAgain) = await CountsAsync();
        Assert.Equal(nightsAfter, nightsAgain);
        Assert.Equal(keysAfter, keysAgain);
        foreach (var night in open)
        {
            Assert.Equal(before[night], await ResolveAsync(night, oldRule: false));
        }
    }
}
