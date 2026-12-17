using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #117 (SC-001, FR-002): on a club whose settings only Membership holds, the copy-first steps put every Borda point,
/// the default table building, the newcomer nights, the default mode and the phase schedule into their owners, value
/// for value; Membership's copy stays; a second run changes nothing, even after Membership's copy changes. Selection's
/// schema change keeps the points of every night snapshot taken before it.
/// </summary>
public sealed class ClubDefaultsCopyTests : IAsyncLifetime
{
    private const string Schedule = "HostCall=Tue 09:00/Wed 00:00;Voting=/Thu 00:00/720,300,60";

    private static readonly string[] SeatingKeys = ["club:table-building", "club:points", "club:newcomer-nights"];

    private static readonly string[] CopySteps =
    [
        "GameKnights.Seating.Application.CopyClubTableBuildingDefaults",
        "GameKnights.Selection.Application.CopyClubSelectionDefaults",
        "GameKnights.GameNights.Application.CopyClubPhaseSchedule",
    ];

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"club-defaults-copy-{Guid.NewGuid():N}.db");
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

    private Task<(ClubTableBuildingDefaults Seating, string Mode, string Schedule)> OwnersAsync() => UseAsync(async sp => (
        await sp.GetRequiredService<ISeatingQueries>().GetClubTableBuildingDefaultsAsync(Ct),
        await sp.GetRequiredService<ISelectionQueries>().GetClubSelectionModeAsync(Ct),
        await sp.GetRequiredService<IGameNightQueries>().GetClubPhaseScheduleAsync(Ct)));

    /// <summary>The club as it stood before #117: every value in Membership's row, none in the owners.</summary>
    private async Task AsBeforeTheUpgradeAsync(ClubSettingsChange membership)
    {
        await UseAsync(async sp =>
        {
            Assert.True((await sp.GetRequiredService<IChangeClubSettings>().ChangeAsync(membership, _organiser, Ct)).IsSuccess);
            var seating = sp.GetRequiredService<IPlacementSettingsRepository>();
            foreach (var key in SeatingKeys)
            {
                await seating.SetAsync(key, null, Ct);
            }

            await seating.SaveAsync(Ct);
            var selection = sp.GetRequiredService<SelectionDbContext>();
            selection.ClubDefaults.RemoveRange(await selection.ClubDefaults.ToListAsync(Ct));
            await selection.SaveChangesAsync(Ct);
            var nights = sp.GetRequiredService<GameNightsDbContext>();
            nights.ClubSchedules.RemoveRange(await nights.ClubSchedules.ToListAsync(Ct));
            await nights.SaveChangesAsync(Ct);
            return 0;
        });
    }

    private async Task CopyAsync()
    {
        foreach (var step in CopySteps)
        {
            using var scope = _factory.Services.CreateScope();
            await scope.ServiceProvider.GetServices<IUpgradeStep>().Single(s => s.GetType().FullName == step).RunAsync(Ct);
        }
    }

    [Fact]
    public async Task Every_value_in_Membership_is_in_its_owner_after_the_upgrade_and_a_second_run_changes_nothing()
    {
        await AsBeforeTheUpgradeAsync(new ClubSettingsChange(
            TableBuilding: "Borda", Borda: new BordaWeights(4, 2.5m, 1, 0.25m), NewcomerNights: 5, SelectionMode: "Democracy", PhaseSchedule: Schedule));
        Assert.Equal((ClubTableBuildingDefaults.Unset, "Democracy", ""), await OwnersAsync());

        await CopyAsync();

        var membership = await UseAsync(sp => sp.GetRequiredService<IMembershipQueries>().GetClubSettingsAsync(Ct));
        var owners = await OwnersAsync();
        Assert.Equal(
            (membership.TableBuilding, new PointsPerRank(membership.Borda.First, membership.Borda.Second, membership.Borda.Third, membership.Borda.Ok), membership.NewcomerNights),
            (owners.Seating.TableBuilding, owners.Seating.Points, owners.Seating.NewcomerNights));
        Assert.Equal(("Borda", new PointsPerRank(4, 2.5m, 1, 0.25m), 5), (owners.Seating.TableBuilding, owners.Seating.Points, owners.Seating.NewcomerNights));
        Assert.Equal((membership.SelectionMode, membership.PhaseSchedule), (owners.Mode, owners.Schedule));
        Assert.Equal(Schedule, owners.Schedule);

        // Membership's copy stays; a second run, after it changed, copies nothing again.
        await UseAsync(async sp => (await sp.GetRequiredService<IChangeClubSettings>().ChangeAsync(
            new ClubSettingsChange(TableBuilding: "ByHand", Borda: new BordaWeights(1, 1, 1, 1), NewcomerNights: 0, PhaseSchedule: ""), _organiser, Ct)).Value);
        await CopyAsync();
        Assert.Equal(owners, await OwnersAsync());
    }

    [Fact]
    public async Task A_night_snapshot_taken_before_the_schema_change_keeps_its_points_and_Seating_reads_them()
    {
        var night = GameNightId.New();
        await UseAsync(async sp =>
        {
            var db = sp.GetRequiredService<SelectionDbContext>();
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261211131609_NightSettingsSnapshot", Ct);
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO selection_NightSettings (GameNightId, Mode, MaxNominationsPerHost, MaxRanks, PointsFirst, PointsSecond, PointsThird, PointsOk, TakenAt) VALUES ({night.Value.ToString().ToUpperInvariant()}, 'Democracy', 3, 3, '4.0', '2.5', '1.0', '0.25', '2026-12-01 12:00:00+00:00')", Ct);
            await migrator.MigrateAsync(cancellationToken: Ct);
            return 0;
        });

        var snapshot = await UseAsync(sp => sp.GetRequiredService<ISelectionQueries>().GetNightSettingsAsync(night, Ct));
        Assert.Equal((4m, 2.5m, 1m, 0.25m), (snapshot.BordaFirst, snapshot.BordaSecond, snapshot.BordaThird, snapshot.BordaOk));
        Assert.Equal(new PointsPerRank(4, 2.5m, 1, 0.25m), await UseAsync(sp => sp.GetRequiredService<ISeatingQueries>().GetNightOpeningPointsAsync(night, Ct)));
    }
}
