using GameKnights.Membership.Contracts;
using Microsoft.Data.Sqlite;

namespace GameKnights.Host.Persistence;

/// <summary>Backups kept in a folder (T195): local runs and tests. A deployment keeps them in Azure Blob Storage.</summary>
public sealed class FolderBackupStore(string folder) : IBackupStore
{
    public async Task SaveAsync(string name, Stream content, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var path = PathOf(name);
        var part = path + ".part";
        await using (var file = File.Create(part))
        {
            await content.CopyToAsync(file, ct);
        }

        File.Move(part, path, overwrite: true);
    }

    public Task<IReadOnlyList<StoredBackup>> ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<StoredBackup>>(Directory.Exists(folder)
            ? [.. new DirectoryInfo(folder).EnumerateFiles().Where(f => f.Extension != ".part").Select(f => new StoredBackup(f.Name, f.Length))]
            : []);

    public Task<Stream?> OpenAsync(string name, CancellationToken ct)
    {
        var path = PathOf(name);
        return Task.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
    }

    public Task DeleteAsync(string name, CancellationToken ct)
    {
        File.Delete(PathOf(name));
        return Task.CompletedTask;
    }

    /// <summary>Names are flat: a name with a folder in it is refused.</summary>
    private string PathOf(string name) =>
        name.Length > 0 && Path.GetFileName(name) == name && name is not ("." or "..")
            ? Path.Combine(folder, name)
            : throw new ArgumentException($"Not a backup name: {name}", nameof(name));
}

/// <summary>
/// The club's SQLite database copied with SQLite's online backup (T195): a consistent copy while the site runs, and a
/// restore that writes the copy over the live file through the same backup, then drops pooled connections.
/// </summary>
public sealed class SqliteClubDatabase(string connectionString) : IClubDatabase
{
    public bool CanCopy => true;

    public async Task CopyToAsync(Stream destination, CancellationToken ct)
    {
        var file = TempFile();
        try
        {
            await using (var live = new SqliteConnection(connectionString))
            await using (var copy = new SqliteConnection(Unpooled(file)))
            {
                await live.OpenAsync(ct);
                await copy.OpenAsync(ct);
                live.BackupDatabase(copy);
            }

            await using var read = File.OpenRead(file);
            await read.CopyToAsync(destination, ct);
        }
        finally
        {
            File.Delete(file);
        }
    }

    public async Task ReplaceWithAsync(Stream source, CancellationToken ct)
    {
        var file = TempFile();
        try
        {
            await using (var write = File.Create(file))
            {
                await source.CopyToAsync(write, ct);
            }

            await using (var copy = new SqliteConnection(Unpooled(file)))
            await using (var live = new SqliteConnection(connectionString))
            {
                await copy.OpenAsync(ct);
                await using (var check = copy.CreateCommand())
                {
                    check.CommandText = "PRAGMA quick_check;";
                    if (await check.ExecuteScalarAsync(ct) is not "ok")
                    {
                        throw new InvalidDataException("The backup is not a sound SQLite database.");
                    }
                }

                await live.OpenAsync(ct);
                copy.BackupDatabase(live);
            }

            SqliteConnection.ClearAllPools();
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static string TempFile() => Path.Combine(Path.GetTempPath(), $"club-backup-{Guid.NewGuid():N}.db");

    private static string Unpooled(string file) => new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString();
}

/// <summary>A database that is not SQLite (SQL Server under Aspire) cannot be backed up by the app.</summary>
public sealed class UncopiedClubDatabase : IClubDatabase
{
    public bool CanCopy => false;

    public Task CopyToAsync(Stream destination, CancellationToken ct) => throw new NotSupportedException();

    public Task ReplaceWithAsync(Stream source, CancellationToken ct) => throw new NotSupportedException();
}
