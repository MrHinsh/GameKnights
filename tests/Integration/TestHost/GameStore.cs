using GameKnights.Library.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameKnights.Tests.Integration;

/// <summary>Library's own store on a SQLite file of its own, migrated and empty.</summary>
public sealed class GameStore : IAsyncDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"games-store-{Guid.NewGuid():N}.db");

    public GamesDbContext NewContext(params IInterceptor[] interceptors) => new(new DbContextOptionsBuilder<GamesDbContext>()
        .UseSqlite($"Data Source={_file}", s => s.MigrationsHistoryTable("games___Migrations"))
        .AddInterceptors(interceptors)
        .Options);

    /// <summary>A store with no tables yet, for a migration test.</summary>
    public static GameStore Empty() => new();

    public static async Task<GameStore> CreateAsync(CancellationToken ct)
    {
        var store = new GameStore();
        await using var db = store.NewContext();
        await db.Database.MigrateAsync(ct);
        return store;
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _file, _file + "-wal", _file + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        return ValueTask.CompletedTask;
    }
}
