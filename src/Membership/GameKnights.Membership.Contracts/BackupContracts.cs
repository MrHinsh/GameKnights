using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Membership.Contracts;

/// <summary>How a backup came to be taken (board 29's "How" column).</summary>
public enum BackupKind
{
    /// <summary>Taken by the backup schedule.</summary>
    Scheduled,

    /// <summary>Taken now by a system admin.</summary>
    TakenBy,

    /// <summary>Taken automatically just before a restore, so the restore can be undone.</summary>
    BeforeRestore,
}

/// <summary>How often the scheduled backup runs (board 29).</summary>
public enum BackupFrequency
{
    Daily,
    Weekly,
}

/// <summary>One backup: a copy of all the club's data in the club's storage.</summary>
public sealed record BackupDto(string Id, DateTimeOffset TakenAt, BackupKind Kind, PersonId? TakenBy, long Size);

/// <summary>
/// The backup schedule (S60): how often, on which day when weekly, and how many days backups are kept. Scheduled
/// backups run at <see cref="BackupSchedule.RunsAt"/> UTC.
/// </summary>
public sealed record BackupScheduleDto(BackupFrequency Frequency, DayOfWeek Day, int KeepDays);

/// <summary>The backup schedule's rules: its default, its limits, and when the next scheduled backup is due.</summary>
public static class BackupSchedule
{
    public const int MinKeepDays = 1;
    public const int MaxKeepDays = 365;

    /// <summary>The time of day (UTC) a scheduled backup runs.</summary>
    public static readonly TimeOnly RunsAt = new(3, 0);

    /// <summary>The schedule until a system admin chooses one: daily, kept 30 days.</summary>
    public static readonly BackupScheduleDto Default = new(BackupFrequency.Daily, DayOfWeek.Tuesday, 30);

    /// <summary>The latest time at or before <paramref name="now"/> that the schedule says a backup should run.</summary>
    public static DateTimeOffset LastDue(BackupScheduleDto schedule, DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();
        var due = new DateTimeOffset(DateOnly.FromDateTime(utc.UtcDateTime).ToDateTime(RunsAt), TimeSpan.Zero);
        if (due > utc)
        {
            due = due.AddDays(-1);
        }

        if (schedule.Frequency == BackupFrequency.Weekly)
        {
            due = due.AddDays(-(((int)due.DayOfWeek - (int)schedule.Day + 7) % 7));
        }

        return due;
    }

    /// <summary>The next time after <paramref name="now"/> that a scheduled backup runs.</summary>
    public static DateTimeOffset Next(BackupScheduleDto schedule, DateTimeOffset now) =>
        LastDue(schedule, now).AddDays(schedule.Frequency == BackupFrequency.Weekly ? 7 : 1);
}

/// <summary>
/// Driving port (FR-054, T195, T213; board 29): system admins see the backups, take one now, restore one (confirmed
/// by typing the club's name; a backup of the site as it is now is taken first) and set the schedule. The scheduled
/// worker takes the backups the schedule says are due and removes those past the kept period. Each action is audited.
/// </summary>
public interface IManageBackups
{
    /// <summary>Every backup, newest first.</summary>
    Task<Result<IReadOnlyList<BackupDto>>> ListAsync(PersonId actor, CancellationToken ct);

    Task<Result<BackupDto>> TakeAsync(PersonId actor, CancellationToken ct);

    /// <summary>Refused unless <paramref name="clubName"/> is the club's name. Returns the backup taken first.</summary>
    Task<Result<BackupDto>> RestoreAsync(string backupId, string clubName, PersonId actor, CancellationToken ct);

    Task<Result<BackupScheduleDto>> GetScheduleAsync(PersonId actor, CancellationToken ct);

    Task<Result<BackupScheduleDto>> SetScheduleAsync(BackupScheduleDto schedule, PersonId actor, CancellationToken ct);

    /// <summary>The scheduled worker: take the backup the schedule says is due, if not yet taken, and remove those past the kept period.</summary>
    Task RunDueAsync(CancellationToken ct);
}

/// <summary>A stored backup as the store sees it: its name, size and when it was written.</summary>
public sealed record StoredBackup(string Name, long Size);

/// <summary>
/// Driven port: where backups are kept (Azure Blob Storage in a deployment, a folder locally and in tests). Names
/// are flat; the store keeps the bytes and nothing else.
/// </summary>
public interface IBackupStore
{
    Task SaveAsync(string name, Stream content, CancellationToken ct);

    Task<IReadOnlyList<StoredBackup>> ListAsync(CancellationToken ct);

    /// <summary>The stored bytes, or null when there is no such name.</summary>
    Task<Stream?> OpenAsync(string name, CancellationToken ct);

    Task DeleteAsync(string name, CancellationToken ct);
}

/// <summary>Driven port: the club's database as one copy, written out for a backup and read back for a restore.</summary>
public interface IClubDatabase
{
    /// <summary>False when this database cannot be copied (backups need the SQLite database every deployment uses).</summary>
    bool CanCopy { get; }

    /// <summary>Write a consistent copy of the whole database to <paramref name="destination"/>.</summary>
    Task CopyToAsync(Stream destination, CancellationToken ct);

    /// <summary>Replace the whole database with the copy read from <paramref name="source"/>.</summary>
    Task ReplaceWithAsync(Stream source, CancellationToken ct);
}

/// <summary>A backup was taken. Audited: by whom (none for the schedule), which backup, how.</summary>
public sealed record BackupTaken(PersonId? Actor, string BackupId, BackupKind Kind) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Actor is null ? Channel.System : Channel.SignedIn;
    public string Action => nameof(BackupTaken);
    public string Subject => "club";
    public string? Before => null;
    public string? After => $"{BackupId} ({Kind})";
}

/// <summary>A backup was restored over the club's data, after a backup of the data as it was. Audited.</summary>
public sealed record BackupRestored(PersonId? Actor, string BackupId, string SavedFirstAs) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(BackupRestored);
    public string Subject => "club";
    public string? Before => SavedFirstAs;
    public string? After => BackupId;
}

/// <summary>A backup past the kept period was removed by the schedule. Audited.</summary>
public sealed record BackupRemoved(PersonId? Actor, string BackupId) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.System;
    public string Action => nameof(BackupRemoved);
    public string Subject => "club";
    public string? Before => BackupId;
    public string? After => null;
}

/// <summary>The backup schedule was changed. Audited: who, before and after.</summary>
public sealed record BackupScheduleChanged(PersonId? Actor, string? Before, string? After) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(BackupScheduleChanged);
    public string Subject => "club";
}
