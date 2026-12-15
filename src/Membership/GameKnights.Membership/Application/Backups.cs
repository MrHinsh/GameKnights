using System.Globalization;
using System.Text.Json;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Membership.Application;

/// <summary>
/// Backups (FR-054, T195, T213; board 29): copies of the whole club database kept in the club's storage. Taken on the
/// schedule, by a system admin now, or automatically before a restore, so a restore loses nothing. The schedule is kept
/// in the same storage, so a restore does not change it. Every action is audited.
/// </summary>
public sealed class ManageBackups(
    ISystemAdminStore admins,
    IMembershipQueries membership,
    IBackupStore store,
    IClubDatabase database,
    TimeProvider clock,
    IRecoveryHost? recovery = null) : IManageBackups
{
    private const string RunPrefix = "restore-";
    private const string RunSuffix = ".json";
    private readonly IRecoveryHost _recovery = recovery ?? new NoRecoveryHost();
    private const string ScheduleName = "schedule.json";
    private const string Prefix = "backup-";
    private const string Suffix = ".db";
    private const string Stamp = "yyyyMMdd'T'HHmmssfff'Z'";

    public async Task<Result<IReadOnlyList<BackupDto>>> ListAsync(PersonId actor, CancellationToken ct) =>
        await RefuseAsync(actor, ct) is { } refused ? refused : Result<IReadOnlyList<BackupDto>>.Ok(await AllAsync(ct));

    public async Task<Result<BackupDto>> TakeAsync(PersonId actor, CancellationToken ct)
    {
        if (await RefuseAsync(actor, ct) is { } refused)
        {
            return refused;
        }

        if (!database.CanCopy)
        {
            return NoCopy();
        }

        var taken = await CopyAsync(BackupKind.TakenBy, actor, ct);
        Audit(new BackupTaken(actor, taken.Id, BackupKind.TakenBy));
        await admins.SaveAsync(ct);
        return Result<BackupDto>.Ok(taken);
    }

    public async Task<Result<RecoveryRunDto>> RestoreAsync(string backupId, string clubName, PersonId actor, CancellationToken ct)
    {
        if (await RefuseAsync(actor, ct) is { } refused)
        {
            return refused;
        }

        // Preflight: the exact name, a database that can be copied, and a backup that is really there.
        var name = (await membership.GetClubSettingsAsync(ct)).Name;
        if (!string.Equals(clubName?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Refuse.Invalid("club-name-mismatch", $"Type the club's name, {name}, to confirm the restore.");
        }

        if (!database.CanCopy)
        {
            return NoCopy();
        }

        if (Parse(backupId, 0) is null || (await store.ListAsync(ct)).All(b => b.Name != backupId))
        {
            return Refuse.NotFound("backup-not-found", "That backup is not in the club's storage.");
        }

        await using (var check = await store.OpenAsync(backupId, ct))
        {
            if (check is not null && await _recovery.KeepsAccessAsync(check, actor, ct) == false)
            {
                return Refuse.Conflict("restore-loses-access", "You are not a system admin in that backup, so you could not manage the site after restoring it. Ask a system admin in that backup to restore it.");
            }
        }

        var run = new RecoveryRunDto(Guid.NewGuid().ToString("N"), backupId, RecoveryState.Preflight, null, null, null, actor, clock.GetUtcNow(), null);
        await JournalAsync(run, ct);
        BackupDto? first = null;
        try
        {
            await using (await _recovery.EnterMaintenanceAsync(ct))
            {
                // Lose nothing: the site as it is now is saved first, so the restore can be undone. Writes are stopped
                // from here until the restored data is checked, so nothing written meanwhile is lost.
                run = await JournalAsync(run with { State = RecoveryState.BackingUp }, ct);
                first = await CopyAsync(BackupKind.BeforeRestore, actor, ct);
                run = await JournalAsync(run with { State = RecoveryState.Restoring, PreRestoreBackupId = first.Id }, ct);
                await ReplaceAsync(backupId, ct);
                run = await JournalAsync(run with { State = RecoveryState.Verifying }, ct);
                var readiness = await _recovery.VerifyAsync(ct);
                admins.ForgetLoaded();

                // The person restoring must still be able to manage the site afterwards, or nobody could undo it.
                if (await admins.GetMembershipAsync(actor, ct) is not { IsSystemAdmin: true })
                {
                    throw new RestoreRefusedException("you are not a system admin in that backup, so you could not manage the site after it");
                }

                run = run with { Readiness = readiness };
            }
        }
        catch (Exception e) when (e is not OperationCanceledException && first is not null)
        {
            return Result<RecoveryRunDto>.Ok(await PutBackAsync(run, first, e, actor, ct));
        }

        // The audit trail is in the restored database, so both entries are written after the restore.
        Audit(new BackupTaken(actor, first!.Id, BackupKind.BeforeRestore));
        Audit(new BackupRestored(actor, backupId, first.Id));
        await admins.SaveAsync(ct);
        run = await JournalAsync(run with
        {
            State = RecoveryState.Ready,
            Result = $"Restored {backupId}. The site as it was just before is kept as {first.Id}. Members have not been told; an organiser can message them.",
            FinishedAt = clock.GetUtcNow(),
        }, ct);
        return Result<RecoveryRunDto>.Ok(run);
    }

    public async Task<Result<RecoveryRunDto>> GetRestoreAsync(string restoreId, PersonId actor, CancellationToken ct)
    {
        if (await RefuseAsync(actor, ct) is { } refused)
        {
            return refused;
        }

        if (string.IsNullOrEmpty(restoreId) || !restoreId.All(char.IsAsciiHexDigitLower) || restoreId.Length != 32)
        {
            return Refuse.NotFound("restore-not-found", "There is no restore with that id.");
        }

        await using var s = await store.OpenAsync(RunPrefix + restoreId + RunSuffix, ct);
        return s is not null && await JsonSerializer.DeserializeAsync<RecoveryRunDto>(s, cancellationToken: ct) is { } run
            ? Result<RecoveryRunDto>.Ok(run)
            : Refuse.NotFound("restore-not-found", "There is no restore with that id.");
    }

    /// <summary>A restore that failed after the backup was taken puts that backup back, so the site is as it was.</summary>
    private async Task<RecoveryRunDto> PutBackAsync(RecoveryRunDto run, BackupDto first, Exception e, PersonId actor, CancellationToken ct)
    {
        var reason = e is RestoreRefusedException ? e.Message : $"the backup could not be used ({e.Message})";
        string put;
        try
        {
            await using (await _recovery.EnterMaintenanceAsync(ct))
            {
                await ReplaceAsync(first.Id, ct);
                await _recovery.VerifyAsync(ct);
                admins.ForgetLoaded();
            }

            Audit(new BackupTaken(actor, first.Id, BackupKind.BeforeRestore));
            Audit(new BackupRestoreFailed(actor, run.BackupId, first.Id, reason));
            await admins.SaveAsync(ct);
            put = $"Not restored: {reason}. The site is as it was before; nothing was lost.";
        }
        catch (Exception again) when (again is not OperationCanceledException)
        {
            put = $"Not restored: {reason}. Putting the site back also failed ({again.Message}); restore {first.Id} to get it back as it was.";
        }

        return await JournalAsync(run with { State = RecoveryState.Failed, Result = put, FinishedAt = clock.GetUtcNow() }, ct);
    }

    private async Task ReplaceAsync(string backupId, CancellationToken ct)
    {
        await using var source = await store.OpenAsync(backupId, ct) ?? throw new InvalidOperationException($"Backup {backupId} went missing.");
        await database.ReplaceWithAsync(source, ct);
    }

    private async Task<RecoveryRunDto> JournalAsync(RecoveryRunDto run, CancellationToken ct)
    {
        using var json = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(run));
        await store.SaveAsync(RunPrefix + run.Id + RunSuffix, json, ct);
        return run;
    }

    private sealed class RestoreRefusedException(string message) : Exception(message);
    public async Task<Result<BackupScheduleDto>> GetScheduleAsync(PersonId actor, CancellationToken ct) =>
        await RefuseAsync(actor, ct) is { } refused ? refused : Result<BackupScheduleDto>.Ok(await ScheduleAsync(ct));

    public async Task<Result<BackupScheduleDto>> SetScheduleAsync(BackupScheduleDto schedule, PersonId actor, CancellationToken ct)
    {
        if (await RefuseAsync(actor, ct) is { } refused)
        {
            return refused;
        }

        if (schedule.KeepDays is < BackupSchedule.MinKeepDays or > BackupSchedule.MaxKeepDays)
        {
            return Refuse.Invalid("backup-keep-days", $"Keep backups for {BackupSchedule.MinKeepDays} to {BackupSchedule.MaxKeepDays} days.");
        }

        if (!Enum.IsDefined(schedule.Frequency) || !Enum.IsDefined(schedule.Day))
        {
            return Refuse.Invalid("backup-schedule", "Choose daily or weekly, and the day for a weekly backup.");
        }

        if (schedule.TimeZone is { } zone && !BackupSchedule.IsKnownZone(zone))
        {
            return Refuse.Invalid("backup-time-zone", $"{zone} is not a time zone this site knows, for example Europe/London.");
        }

        var before = await ScheduleAsync(ct);
        using var json = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(schedule));
        await store.SaveAsync(ScheduleName, json, ct);
        Audit(new BackupScheduleChanged(actor, Describe(before), Describe(schedule)));
        await admins.SaveAsync(ct);
        return Result<BackupScheduleDto>.Ok(schedule);
    }

    public async Task RunDueAsync(CancellationToken ct)
    {
        if (!database.CanCopy)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var schedule = await ScheduleAsync(ct);
        var zone = BackupSchedule.ZoneOf(schedule, (await membership.GetClubSettingsAsync(ct)).TimeZone);
        var all = await AllAsync(ct);
        if (!all.Any(b => b.Kind == BackupKind.Scheduled && b.TakenAt >= BackupSchedule.LastDue(schedule, zone, now)))
        {
            var taken = await CopyAsync(BackupKind.Scheduled, null, ct);
            Audit(new BackupTaken(null, taken.Id, BackupKind.Scheduled));
            all = [taken, .. all];
        }

        // Backups past the kept period go; the newest always stays.
        foreach (var old in all.Skip(1).Where(b => b.TakenAt < now.AddDays(-schedule.KeepDays)))
        {
            await store.DeleteAsync(old.Id, ct);
            Audit(new BackupRemoved(null, old.Id));
        }

        await admins.SaveAsync(ct);
    }

    private async Task<BackupDto> CopyAsync(BackupKind kind, PersonId? by, CancellationToken ct)
    {
        var at = clock.GetUtcNow();
        var who = kind == BackupKind.Scheduled || by is null ? "" : "-" + by.Value.Value.ToString("N");
        var name = $"{Prefix}{at.UtcDateTime.ToString(Stamp, CultureInfo.InvariantCulture)}-{Word(kind)}{who}{Suffix}";
        using var copy = new MemoryStream();
        await database.CopyToAsync(copy, ct);
        copy.Position = 0;
        await store.SaveAsync(name, copy, ct);
        return Parse(name, copy.Length)!;
    }

    private async Task<IReadOnlyList<BackupDto>> AllAsync(CancellationToken ct) =>
        [.. (await store.ListAsync(ct)).Select(b => Parse(b.Name, b.Size)).OfType<BackupDto>().OrderByDescending(b => b.TakenAt).ThenByDescending(b => b.Id, StringComparer.Ordinal)];

    private async Task<BackupScheduleDto> ScheduleAsync(CancellationToken ct)
    {
        await using var s = await store.OpenAsync(ScheduleName, ct);
        return s is null ? BackupSchedule.Default : await JsonSerializer.DeserializeAsync<BackupScheduleDto>(s, cancellationToken: ct) ?? BackupSchedule.Default;
    }

    /// <summary>A backup's name carries when it was taken, how, and by whom: backup-20261208T030000000Z-scheduled.db.</summary>
    public static BackupDto? Parse(string name, long size)
    {
        if (!name.StartsWith(Prefix, StringComparison.Ordinal) || !name.EndsWith(Suffix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = name[Prefix.Length..^Suffix.Length].Split('-');
        if (parts.Length < 2
            || !DateTimeOffset.TryParseExact(parts[0], Stamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at))
        {
            return null;
        }

        BackupKind? kind = parts[1] switch
        {
            "scheduled" => BackupKind.Scheduled,
            "taken" => BackupKind.TakenBy,
            "before" when parts.Length > 2 && parts[2] == "restore" => BackupKind.BeforeRestore,
            _ => null,
        };
        var rest = kind == BackupKind.BeforeRestore ? parts.Skip(3) : parts.Skip(2);
        PersonId? by = rest.FirstOrDefault() is { } id && Guid.TryParseExact(id, "N", out var g) ? new PersonId(g) : null;
        return kind is null ? null : new BackupDto(name, at, kind.Value, by, size);
    }

    private static string Word(BackupKind kind) => kind switch
    {
        BackupKind.Scheduled => "scheduled",
        BackupKind.TakenBy => "taken",
        _ => "before-restore",
    };

    private static string Describe(BackupScheduleDto s) =>
        (s.Frequency == BackupFrequency.Weekly ? $"Weekly on {s.Day}" : "Daily")
        + $" at {(s.LocalTime ?? BackupSchedule.RunsAt).ToString("HH:mm", CultureInfo.InvariantCulture)} {s.TimeZone ?? "club time"}, kept {s.KeepDays} days";

    private static Refusal NoCopy() =>
        Refuse.Conflict("backups-unavailable", "Backups need the club's SQLite database; this site uses another database.");

    private void Audit(GameKnights.SharedKernel.Events.DomainEvent e) => admins.Outbox.Add(e with { OccurredAt = clock.GetUtcNow() });

    private async Task<Refusal?> RefuseAsync(PersonId actor, CancellationToken ct) =>
        await admins.GetMembershipAsync(actor, ct) is { IsSystemAdmin: true }
            ? null
            : Refuse.Forbidden("not-system-admin", "Only system admins can see and use backups.");
}
