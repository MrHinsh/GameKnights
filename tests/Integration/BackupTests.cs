using System.Text;
using GameKnights.Host.Persistence;
using Microsoft.Data.Sqlite;

namespace GameKnights.Tests.Integration;

/// <summary>
/// T195, T213: the folder store keeps, lists, opens and removes backups by flat name; the SQLite database is copied
/// while the site has it open, and a restore writes the copy back over the live file.
/// </summary>
public sealed class BackupTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"bgc-backups-{Guid.NewGuid():N}");
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-backup-db-{Guid.NewGuid():N}.db");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_folder_store_keeps_lists_opens_and_removes_a_backup()
    {
        var store = new FolderBackupStore(_folder);
        await store.SaveAsync("backup-20261210T030000000Z-scheduled.db", new MemoryStream(Encoding.UTF8.GetBytes("club")), Ct);

        var listed = Assert.Single(await store.ListAsync(Ct));
        Assert.Equal(("backup-20261210T030000000Z-scheduled.db", 4L), (listed.Name, listed.Size));
        await using (var read = (await store.OpenAsync(listed.Name, Ct))!)
        {
            Assert.Equal("club", await new StreamReader(read).ReadToEndAsync(Ct));
        }

        Assert.Null(await store.OpenAsync("missing.db", Ct));
        await store.DeleteAsync(listed.Name, Ct);
        Assert.Empty(await store.ListAsync(Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => store.OpenAsync("../club.db", Ct));
    }

    [Fact]
    public async Task The_database_is_copied_while_open_and_a_restore_puts_the_copy_back()
    {
        var live = $"Data Source={_db}";
        await ExecAsync(live, "CREATE TABLE nights(name TEXT); INSERT INTO nights VALUES ('Monday');");
        var database = new SqliteClubDatabase(live);

        // The site holds a connection open while the copy is taken.
        await using var site = new SqliteConnection(live);
        await site.OpenAsync(Ct);
        using var copy = new MemoryStream();
        await database.CopyToAsync(copy, Ct);
        await site.CloseAsync();

        await ExecAsync(live, "INSERT INTO nights VALUES ('Tuesday');");
        Assert.Equal(2L, await CountAsync(live));

        copy.Position = 0;
        await database.ReplaceWithAsync(copy, Ct);

        Assert.Equal(1L, await CountAsync(live));
    }

    [Fact]
    public async Task A_file_that_is_not_a_database_is_not_restored()
    {
        var live = $"Data Source={_db}";
        await ExecAsync(live, "CREATE TABLE nights(name TEXT); INSERT INTO nights VALUES ('Monday');");

        await Assert.ThrowsAnyAsync<Exception>(() => new SqliteClubDatabase(live).ReplaceWithAsync(new MemoryStream(Encoding.UTF8.GetBytes("not a database")), Ct));

        Assert.Equal(1L, await CountAsync(live));
    }

    private static async Task ExecAsync(string cs, string sql)
    {
        await using var c = new SqliteConnection(cs);
        await c.OpenAsync(Ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(Ct);
    }

    private static async Task<long> CountAsync(string cs)
    {
        await using var c = new SqliteConnection(cs);
        await c.OpenAsync(Ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM nights;";
        return (long)(await cmd.ExecuteScalarAsync(Ct))!;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }

        File.Delete(_db);
    }
}
