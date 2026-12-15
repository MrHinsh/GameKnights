using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Backups (FR-054, T195, T213; system admins only): see them, take one now, restore one, and the schedule.</summary>
public partial interface IClubApi
{
    /// <summary>ListBackups: the schedule and every backup, newest first.</summary>
    Task<ApiResult<BackupsView>> ListBackupsAsync(CancellationToken ct = default);

    /// <summary>TakeBackup: a backup of all the club's data, now.</summary>
    Task<ApiResult<BackupView>> TakeBackupAsync(CancellationToken ct = default);

    /// <summary>RestoreBackup: refused unless the club's name is typed; a backup of the site as it is now is taken first.</summary>
    Task<ApiResult<BackupRestoredView>> RestoreBackupAsync(string backupId, string clubName, CancellationToken ct = default);

    /// <summary>GetRestoreStatus: where a restore has got to, by the restoreId RestoreBackup returned.</summary>
    Task<ApiResult<RestoreStatusView>> GetRestoreStatusAsync(string restoreId, CancellationToken ct = default);

    /// <summary>GetBackupSchedule: how often backups run and how long they are kept.</summary>
    Task<ApiResult<BackupScheduleView>> GetBackupScheduleAsync(CancellationToken ct = default);

    /// <summary>SetBackupSchedule: change how often backups run and how long they are kept.</summary>
    Task<ApiResult<BackupScheduleView>> SetBackupScheduleAsync(SaveBackupScheduleRequest schedule, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<BackupsView>> ListBackupsAsync(CancellationToken ct = default) =>
        SendAsync<BackupsView>(HttpMethod.Get, "api/admin/backups", null, ct);

    public Task<ApiResult<BackupView>> TakeBackupAsync(CancellationToken ct = default) =>
        SendAsync<BackupView>(HttpMethod.Post, "api/admin/backups", null, ct);

    public Task<ApiResult<BackupRestoredView>> RestoreBackupAsync(string backupId, string clubName, CancellationToken ct = default) =>
        SendAsync<BackupRestoredView>(HttpMethod.Post, $"api/admin/backups/{Uri.EscapeDataString(backupId)}/restore", new RestoreBackupRequest(clubName), ct);

    public Task<ApiResult<RestoreStatusView>> GetRestoreStatusAsync(string restoreId, CancellationToken ct = default) =>
        SendAsync<RestoreStatusView>(HttpMethod.Get, $"api/admin/backups/restores/{Uri.EscapeDataString(restoreId)}", null, ct);

    public Task<ApiResult<BackupScheduleView>> GetBackupScheduleAsync(CancellationToken ct = default) =>
        SendAsync<BackupScheduleView>(HttpMethod.Get, "api/admin/backups/schedule", null, ct);

    public Task<ApiResult<BackupScheduleView>> SetBackupScheduleAsync(SaveBackupScheduleRequest schedule, CancellationToken ct = default) =>
        SendAsync<BackupScheduleView>(HttpMethod.Put, "api/admin/backups/schedule", schedule, ct);
}
