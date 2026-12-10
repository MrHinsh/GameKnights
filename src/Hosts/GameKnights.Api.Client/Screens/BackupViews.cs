namespace GameKnights.Api.Client.Screens;

/// <summary>One backup on board 29: when it was taken, how ("Scheduled", "Taken by Martin", "Before a restore by Martin"), its size in bytes.</summary>
public sealed record BackupView(string Id, DateTimeOffset TakenAt, string How, long Size);

/// <summary>The backup schedule (S60): Daily or Weekly, the day for weekly, days kept, and when the next one runs (UTC).</summary>
public sealed record BackupScheduleView(string Frequency, DayOfWeek Day, int KeepDays, DateTimeOffset NextBackup);

/// <summary>Board 29: the schedule, the backups newest first, and the club's name a restore is confirmed with.</summary>
public sealed record BackupsView(BackupScheduleView Schedule, IReadOnlyList<BackupView> Backups, string ClubName);

/// <summary>A new schedule: Frequency is "Daily" or "Weekly".</summary>
public sealed record SaveBackupScheduleRequest(string Frequency, DayOfWeek Day, int KeepDays);

/// <summary>A restore, confirmed by typing the club's name.</summary>
public sealed record RestoreBackupRequest(string ClubName);

/// <summary>A restore done: the backup restored, and the backup of the site as it was, taken first.</summary>
public sealed record BackupRestoredView(string Restored, BackupView SavedFirst);
