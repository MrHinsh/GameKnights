using System.Collections.Concurrent;
using GameKnights.GameNights.Data;
using GameKnights.Host.Persistence;
using GameKnights.SharedKernel.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #55 WP1 (research.md R2): at start every registered upgrade step runs once, each in its own scope, once the
/// database exists and before the sample club is seeded, and before the workers are let go.
/// </summary>
public sealed class UpgradeStepStartTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"upgrade-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Every_upgrade_step_runs_once_in_its_own_scope_after_the_database_is_made_and_before_seeding()
    {
        var runs = new ConcurrentBag<Run>();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={_file}")
            .UseSetting("Backups:Folder", _file + ".backups")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", "Warning")
            .ConfigureServices(s =>
            {
                s.AddSingleton(runs);
                s.AddScoped<IUpgradeStep, FirstStep>();
                s.AddScoped<IUpgradeStep, SecondStep>();
                s.AddScoped<IUpgradeStep>(sp => new FactoryStep(runs, sp, sp.GetRequiredService<GameNightsDbContext>(), sp.GetRequiredService<DatabasePreparation>()));
            }));
        _ = factory.Services;

        Assert.Equal(3, runs.Count);
        Assert.Single(runs, r => r.Step == nameof(FirstStep));
        Assert.Single(runs, r => r.Step == nameof(SecondStep));
        Assert.Single(runs, r => r.Step == nameof(FactoryStep));
        Assert.Equal(3, runs.Select(r => r.Scope).Distinct().Count());
        Assert.All(runs, r =>
        {
            Assert.True(r.TablesExist, "The database is made before a step runs.");
            Assert.Equal(0, r.NightsSeeded);
            Assert.False(r.ReadyWhenRun, "Workers wait until every step has run.");
        });

        // The sample club is seeded after the steps.
        using var scope = factory.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<GameNightsDbContext>().GameNights.AnyAsync(TestContext.Current.CancellationToken));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _file, _file + "-wal", _file + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_file + ".backups")) Directory.Delete(_file + ".backups", true); } catch (IOException) { }
    }

    private sealed record Run(string Step, object Scope, bool TablesExist, int NightsSeeded, bool ReadyWhenRun);

    private abstract class RecordingStep(ConcurrentBag<Run> runs, IServiceProvider scope, GameNightsDbContext db, DatabasePreparation preparation) : IUpgradeStep
    {
        public async Task RunAsync(CancellationToken ct)
        {
            int count;
            bool exists;
            try
            {
                count = await db.GameNights.CountAsync(ct);
                exists = true;
            }
            catch (SqliteException)
            {
                count = -1;
                exists = false;
            }

            runs.Add(new Run(GetType().Name, scope, exists, count, preparation.IsReady));
        }
    }

    private sealed class FirstStep(ConcurrentBag<Run> runs, IServiceProvider scope, GameNightsDbContext db, DatabasePreparation preparation)
        : RecordingStep(runs, scope, db, preparation);

    private sealed class SecondStep(ConcurrentBag<Run> runs, IServiceProvider scope, GameNightsDbContext db, DatabasePreparation preparation)
        : RecordingStep(runs, scope, db, preparation);

    /// <summary>A step registered by factory, not by type.</summary>
    private sealed class FactoryStep(ConcurrentBag<Run> runs, IServiceProvider scope, GameNightsDbContext db, DatabasePreparation preparation)
        : RecordingStep(runs, scope, db, preparation);
}
