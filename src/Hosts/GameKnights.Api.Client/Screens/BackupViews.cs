namespace GameKnights.Api.Client.Screens;

/// <summary>One backup on board 29: when it was taken, how ("Scheduled", "Taken by Martin", "Before a restore by Martin"), its size in bytes.</summary>
public sealed record BackupView(string Id, DateTimeOffset TakenAt, string How, long Size);

/// <summary>
/// The backup schedule (S60, T264): Daily or Weekly, the day for weekly, days kept, when the next one runs (in the club's
/// time zone), and the local time and time zone it runs at.
/// </summary>
public sealed record BackupScheduleView(string Frequency, DayOfWeek Day, int KeepDays, DateTimeOffset NextBackup, TimeOnly? LocalTime = null, string? TimeZone = null);

/// <summary>Board 29: the schedule, the backups newest first, and the club's name a restore is confirmed with.</summary>
public sealed record BackupsView(BackupScheduleView Schedule, IReadOnlyList<BackupView> Backups, string ClubName);

/// <summary>A new schedule: Frequency is "Daily" or "Weekly"; LocalTime defaults to 03:00 and TimeZone to the club's.</summary>
public sealed record SaveBackupScheduleRequest(string Frequency, DayOfWeek Day, int KeepDays, TimeOnly? LocalTime = null, string? TimeZone = null);

/// <summary>A restore, confirmed by typing the club's name.</summary>
public sealed record RestoreBackupRequest(string ClubName);

/// <summary>
/// A restore (T264): the backup restored, the backup of the site as it was (taken first; null if the restore stopped
/// before it), and its run: RestoreId for GetRestoreStatus, State (Ready or Failed), Readiness and Result.
/// </summary>
public sealed record BackupRestoredView(string Restored, BackupView? SavedFirst, string RestoreId = "", string State = "", string? Readiness = null, string? Result = null);

/// <summary>A restore's run (T264): Preflight, BackingUp, Restoring, Verifying, then Ready or Failed (the site as it was before).</summary>
public sealed record RestoreStatusView(string RestoreId, string Restored, string State, string? SavedFirst, string? Readiness, string? Result, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt);
