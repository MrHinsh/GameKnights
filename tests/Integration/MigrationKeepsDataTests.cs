using GameKnights.Host.Persistence;
using GameKnights.SharedKernel.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// At no time lose anything: the live site's database is upgraded on deploy, so the migrations added in this change
/// must keep every row. A club with real-shaped data (the sample club: made-up names, nights, ballots, tables, audit) is
/// made, copied, taken back to the migration before the new ones, and upgraded the way the site upgrades on start;
/// every table keeps every row, and the audit trail keeps every value it had.
/// </summary>
public sealed class MigrationKeepsDataTests : IDisposable
{
    /// <summary>The migrations this change adds, by module, oldest first. A later change adds its own here.</summary>
    private static readonly (Func<string, DbContext> Context, string FirstNew)[] NewMigrations =
    [
        (file => new GameKnights.Membership.Data.MembershipDbContext(new DbContextOptionsBuilder<GameKnights.Membership.Data.MembershipDbContext>()
            .UseSqlite($"Data Source={file};Pooling=False", s => s.MigrationsHistoryTable(GameKnights.Membership.Data.MembershipDbContext.MigrationsTable)).Options),
            "AuditOriginAndVisibility"),
    ];

    private readonly string _seeded = Path.Combine(Path.GetTempPath(), $"bgc-migrate-seed-{Guid.NewGuid():N}.db");
    private readonly string _copy = Path.Combine(Path.GetTempPath(), $"bgc-migrate-copy-{Guid.NewGuid():N}.db");

    [Fact]
    public async Task Upgrading_a_copy_of_a_club_keeps_every_row()
    {
        var ct = TestContext.Current.CancellationToken;
        await using (var seeding = Start(_seeded, seed: true))
        {
            _ = seeding.Server;
        }

        SqliteConnection.ClearAllPools();
        File.Copy(_seeded, _copy);

        // The copy as the live site holds it today: each module before the migrations this change adds.
        foreach (var (context, firstNew) in NewMigrations)
        {
            await using var db = context(_copy);
            var all = db.Database.GetMigrations().ToList();
            var before = all[all.FindIndex(m => m.EndsWith("_" + firstNew, StringComparison.Ordinal)) - 1];
            await db.GetService<IMigrator>().MigrateAsync(before, ct);
        }

        var rowsBefore = await CountRowsAsync(_copy, ct);
        var auditBefore = await AuditAsync(_copy, ct);
        Assert.True(rowsBefore.Values.Sum() > 50, "The sample club should hold real-shaped data.");
        Assert.NotEmpty(auditBefore);

        // Upgraded as the site upgrades: on start, before it opens.
        await using var app = Start(_copy, seed: false);
        _ = app.Server;

        var rowsAfter = await CountRowsAsync(_copy, ct);
        foreach (var (table, count) in rowsBefore)
        {
            Assert.True(rowsAfter.TryGetValue(table, out var now) && now == count, $"{table}: {count} rows before, {now} after.");
        }

        Assert.Equal(auditBefore, await AuditAsync(_copy, ct));
        using var check = app.Services.CreateScope();
        foreach (var type in Database.ModuleContexts)
        {
            Assert.Empty(await ((OutboxDbContextBase)check.ServiceProvider.GetRequiredService(type)).Database.GetPendingMigrationsAsync(ct));
        }
    }

    private static WebApplicationFactory<Program> Start(string file, bool seed) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Testing")
            .UseSetting("Database:Sqlite", $"Data Source={file}")
            .UseSetting("Auth:UseDevelopmentSignIn", seed ? "true" : "false")
            .UseSetting("Seed:SampleClub", seed ? "true" : "false")
            .UseSetting("Workers:Enabled", "false"));

    private static async Task<Dictionary<string, long>> CountRowsAsync(string file, CancellationToken ct)
    {
        await using var c = new SqliteConnection($"Data Source={file};Pooling=False");
        await c.OpenAsync(ct);
        var tables = new List<string>();
        await using (var list = c.CreateCommand())
        {
            list.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '%___Migrations' AND name <> '__EFMigrationsLock'";
            await using var r = await list.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                tables.Add(r.GetString(0));
            }
        }

        var counts = new Dictionary<string, long>();
        foreach (var t in tables)
        {
            await using var count = c.CreateCommand();
            count.CommandText = $"SELECT COUNT(*) FROM \"{t}\"";
            counts[t] = (long)(await count.ExecuteScalarAsync(ct))!;
        }

        return counts;
    }

    private static async Task<List<string>> AuditAsync(string file, CancellationToken ct)
    {
        await using var c = new SqliteConnection($"Data Source={file};Pooling=False");
        await c.OpenAsync(ct);
        await using var q = c.CreateCommand();
        q.CommandText = "SELECT Id, EventId, At, Actor, Channel, Action, Subject, Before, After FROM membership_AuditEntry ORDER BY Id";
        await using var r = await q.ExecuteReaderAsync(ct);
        var rows = new List<string>();
        while (await r.ReadAsync(ct))
        {
            rows.Add(string.Join("|", Enumerable.Range(0, r.FieldCount).Select(i => r.IsDBNull(i) ? "<null>" : r.GetValue(i).ToString())));
        }

        return rows;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _seeded, _copy }.SelectMany(f => new[] { f, f + "-wal", f + "-shm" }))
        {
            try { File.Delete(f); } catch (IOException) { }
        }
    }
}
