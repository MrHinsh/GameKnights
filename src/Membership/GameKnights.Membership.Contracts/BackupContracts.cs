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
public sealed record BackupDto(string Id, DateTimeOffset TakenAt, BackupKind Kind, PersonId? TakenBy, long Size);/// <summary>
/// The backup schedule (FR-054, T264): how often, on which day when weekly, at what local time in which time zone, and
/// how many days backups are kept. A missing <see cref="LocalTime"/> is 03:00; a missing <see cref="TimeZone"/> is the
/// club's own time zone, so a club that moves zone keeps its backups at night.
/// </summary>
public sealed record BackupScheduleDto(BackupFrequency Frequency, DayOfWeek Day, int KeepDays, TimeOnly? LocalTime = null, string? TimeZone = null);

/// <summary>The backup schedule's rules: its default, its limits, and when the next scheduled backup is due.</summary>
public static class BackupSchedule
{
    public const int MinKeepDays = 1;
    public const int MaxKeepDays = 365;

    /// <summary>The local time of day a scheduled backup runs when the schedule names none.</summary>
    public static readonly TimeOnly RunsAt = new(3, 0);

    /// <summary>The schedule until a system admin chooses one: weekly on Tuesday at 03:00 club time, kept 30 days (Q04).</summary>
    public static readonly BackupScheduleDto Default = new(BackupFrequency.Weekly, DayOfWeek.Tuesday, 30);

    /// <summary>The time zone a schedule runs in: its own, else the club's, else UTC when neither is known here.</summary>
    public static TimeZoneInfo ZoneOf(BackupScheduleDto schedule, string? clubTimeZone) =>
        Find(schedule.TimeZone) ?? Find(clubTimeZone) ?? TimeZoneInfo.Utc;

    /// <summary>True when <paramref name="id"/> is a time zone this server knows.</summary>
    public static bool IsKnownZone(string? id) => Find(id) is not null;

    /// <summary>The latest time at or before <paramref name="now"/> that the schedule says a backup should run, in UTC.</summary>
    public static DateTimeOffset LastDue(BackupScheduleDto schedule, DateTimeOffset now) => LastDue(schedule, TimeZoneInfo.Utc, now);

    /// <summary>
    /// The latest time at or before <paramref name="now"/> that a backup should run, the schedule's local time in
    /// <paramref name="zone"/>. Daylight saving is safe: a local time skipped when clocks go forward runs at the first
    /// valid minute after it, and a local time that happens twice when clocks go back runs once, at the first of them.
    /// </summary>
    public static DateTimeOffset LastDue(BackupScheduleDto schedule, TimeZoneInfo zone, DateTimeOffset now)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime).AddDays(1);
        for (var i = 0; i < 16; i++, day = day.AddDays(-1))
        {
            if (Runs(schedule, day) && At(schedule, zone, day) is var due && due <= now)
            {
                return due;
            }
        }

        throw new InvalidOperationException("No backup time in the last two weeks.");
    }

    /// <summary>The next time after <paramref name="now"/> that a scheduled backup runs, in UTC.</summary>
    public static DateTimeOffset Next(BackupScheduleDto schedule, DateTimeOffset now) => Next(schedule, TimeZoneInfo.Utc, now);

    /// <summary>The next time after <paramref name="now"/> that a scheduled backup runs, the schedule's local time in <paramref name="zone"/>.</summary>
    public static DateTimeOffset Next(BackupScheduleDto schedule, TimeZoneInfo zone, DateTimeOffset now)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime).AddDays(-1);
        for (var i = 0; i < 16; i++, day = day.AddDays(1))
        {
            if (Runs(schedule, day) && At(schedule, zone, day) is var due && due > now)
            {
                return due;
            }
        }

        throw new InvalidOperationException("No backup time in the next two weeks.");
    }

    private static bool Runs(BackupScheduleDto schedule, DateOnly day) =>
        schedule.Frequency == BackupFrequency.Daily || day.DayOfWeek == schedule.Day;

    private static DateTimeOffset At(BackupScheduleDto schedule, TimeZoneInfo zone, DateOnly day)
    {
        var local = day.ToDateTime(schedule.LocalTime ?? RunsAt, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    private static TimeZoneInfo? Find(string? id) =>
        !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : null;
}

/// <summary>Where a restore has got to (FR-054b, T264). Ready and Failed are the end; Failed always leaves the site as it was before.</summary>
public enum RecoveryState
{
    Preflight,
    BackingUp,
    Restoring,
    Verifying,
    Ready,
    Failed,
}

/// <summary>
/// One restore (FR-054b, T264): its id (the restoreId), which backup, where it has got to, the backup taken just before,
/// what the readiness check found and the result for the system admin. Kept beside the backups, not in the database
/// being replaced, so it survives the restore and a failed one.
/// </summary>
public sealed record RecoveryRunDto(
    string Id,
    string BackupId,
    RecoveryState State,
    string? PreRestoreBackupId,
    string? Readiness,
    string? Result,
    PersonId StartedBy,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt);

/// <summary>
/// Driven port (FR-054b, T264): what the host does around a restore. Maintenance stops every write to the club's data
/// until it is disposed; verifying brings the restored data up to this version (migrations) and makes sure messages
/// already sent before the restore are not sent again, then says what it found.
/// </summary>
public interface IRecoveryHost
{
    Task<IAsyncDisposable> EnterMaintenanceAsync(CancellationToken ct);

    /// <summary>
    /// Preflight: whether <paramref name="person"/> is a system admin in the backup, so they can still manage the site
    /// after restoring it. Null when the backup cannot say (one older than the role); the restore then checks after.
    /// </summary>
    Task<bool?> KeepsAccessAsync(Stream backup, PersonId person, CancellationToken ct);

    /// <summary>Ready the restored data; throws when it cannot be used. Returns what was checked, for the admin's report.</summary>
    Task<string> VerifyAsync(CancellationToken ct);
}

/// <summary>Used where no host takes part (unit tests): no maintenance, nothing to verify.</summary>
public sealed class NoRecoveryHost : IRecoveryHost
{
    public Task<IAsyncDisposable> EnterMaintenanceAsync(CancellationToken ct) => Task.FromResult<IAsyncDisposable>(new Nothing());

    public Task<bool?> KeepsAccessAsync(Stream backup, PersonId person, CancellationToken ct) => Task.FromResult<bool?>(null);

    public Task<string> VerifyAsync(CancellationToken ct) => Task.FromResult("Nothing to verify.");

    private sealed class Nothing : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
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

    /// <summary>
    /// Refused unless <paramref name="clubName"/> is the club's name. Once begun, returns the restore's run: Ready, or
    /// Failed with the site put back as it was before.
    /// </summary>
    Task<Result<RecoveryRunDto>> RestoreAsync(string backupId, string clubName, PersonId actor, CancellationToken ct);

    /// <summary>A restore's run, by the restoreId the restore returned.</summary>
    Task<Result<RecoveryRunDto>> GetRestoreAsync(string restoreId, PersonId actor, CancellationToken ct);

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

/// <summary>A restore failed and the site was put back as it was before it (T264). Audited: which backup, the reason.</summary>
public sealed record BackupRestoreFailed(PersonId? Actor, string BackupId, string SavedFirstAs, string Reason) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(BackupRestoreFailed);
    public string Subject => "club";
    public string? Before => SavedFirstAs;
    public string? After => $"{BackupId} not restored: {Reason}";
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
