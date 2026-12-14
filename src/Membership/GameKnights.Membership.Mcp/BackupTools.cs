using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using ModelContextProtocol.Server;

namespace GameKnights.Membership.Mcp;

/// <summary>Backups for an AI assistant (FR-054, T195, T213; system admins only).</summary>
[McpServerToolType]
public sealed class BackupTools
{
    [McpServerTool(Name = "list_backups", ReadOnly = true)]
    [Description("System admins: the backup schedule and every backup of the club's data kept in the club's storage, newest first, each with when it was taken, how (Scheduled, Taken by someone, or Before a restore) and its size in bytes; also the club's name, which a restore must be confirmed with. Refused for anyone who is not a system admin.")]
    public static async Task<BackupsView> ListBackups(IClubApi api, CancellationToken ct = default) =>
        Answer.From(await api.ListBackupsAsync(ct));

    [McpServerTool(Name = "take_backup")]
    [Description("System admins: take a backup of all the club's data now, into the club's storage. Recorded in the audit trail.")]
    public static async Task<BackupView> TakeBackup(IClubApi api, CancellationToken ct = default) =>
        Answer.From(await api.TakeBackupAsync(ct));

    [McpServerTool(Name = "restore_backup", Destructive = true)]
    [Description("System admins: restore a backup (its id from list_backups). Everything on the site goes back to how it was then; a backup of the site as it is now is taken first, so the restore can be undone by restoring that one, and changes are paused until the restored data is checked. Returns the restoreId and the State: Ready, or Failed with the site put back as it was. Members are not told; an organiser can message them. Confirm with the person first, and pass the club's name exactly as they type it; a wrong name is refused. Recorded in the audit trail.")]
    public static async Task<BackupRestoredView> RestoreBackup(
        IClubApi api,
        [Description("The backup's id, from list_backups.")] string backupId,
        [Description("The club's name, typed by the person to confirm.")] string clubName,
        CancellationToken ct = default) =>
        Answer.From(await api.RestoreBackupAsync(backupId, clubName, ct));

    [McpServerTool(Name = "get_restore_status", ReadOnly = true)]
    [Description("System admins: where a restore has got to, by the restoreId restore_backup returned: Preflight, BackingUp, Restoring, Verifying, then Ready or Failed (the site put back as it was), with what the readiness check found and the result.")]
    public static async Task<RestoreStatusView> GetRestoreStatus(
        IClubApi api,
        [Description("The restoreId restore_backup returned.")] string restoreId,
        CancellationToken ct = default) =>
        Answer.From(await api.GetRestoreStatusAsync(restoreId, ct));

    [McpServerTool(Name = "get_backup_schedule", ReadOnly = true)]
    [Description("System admins: how often backups are taken (Daily, or Weekly on a day), the local time and time zone they run at, how many days they are kept, and when the next one runs.")]
    public static async Task<BackupScheduleView> GetBackupSchedule(IClubApi api, CancellationToken ct = default) =>
        Answer.From(await api.GetBackupScheduleAsync(ct));

    [McpServerTool(Name = "set_backup_schedule")]
    [Description("System admins: change how often backups are taken and how long they are kept. Backups older than the kept period are removed (the newest always stays). Recorded in the audit trail.")]
    public static async Task<BackupScheduleView> SetBackupSchedule(
        IClubApi api,
        [Description("Daily or Weekly.")] string frequency,
        [Description("For Weekly, the day: Monday to Sunday.")] DayOfWeek day,
        [Description("How many days backups are kept, 1 to 365.")] int keepDays,
        [Description("The local time they run, HH:mm; 03:00 when left out.")] TimeOnly? localTime = null,
        [Description("The time zone, for example Europe/London; the club's own when left out.")] string? timeZone = null,
        CancellationToken ct = default) =>
        Answer.From(await api.SetBackupScheduleAsync(new SaveBackupScheduleRequest(frequency, day, keepDays, localTime, timeZone), ct));
}
