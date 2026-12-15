using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// The Backups page (FR-054, T195, T213; board 29): Membership's backups use case with People's names for "Taken by".
/// System admins only; every action is audited by the use case.
/// </summary>
public sealed class BackupsScreen(CurrentMember current, IManageBackups backups, IMembershipQueries membership, IPeopleQueries people, TimeProvider clock)
{
    public async Task<ApiResult<BackupsView>> ListAsync(CancellationToken ct)
    {
        if (await MeAsync() is not { } me)
        {
            return SignIn<BackupsView>();
        }

        var schedule = await backups.GetScheduleAsync(me, ct);
        if (!schedule.IsSuccess)
        {
            return ApiResult<BackupsView>.Fail(schedule.Refusal!);
        }

        var list = await backups.ListAsync(me, ct);
        if (!list.IsSuccess)
        {
            return ApiResult<BackupsView>.Fail(list.Refusal!);
        }

        var names = await NamesAsync(list.Value!, ct);
        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = Zone(settings.TimeZone);
        return ApiResult<BackupsView>.Success(new BackupsView(
            Schedule(schedule.Value!, zone), [.. list.Value!.Select(b => View(b, names, zone))], settings.Name));
    }

    public async Task<ApiResult<BackupView>> TakeAsync(CancellationToken ct)
    {
        if (await MeAsync() is not { } me)
        {
            return SignIn<BackupView>();
        }

        var r = await backups.TakeAsync(me, ct);
        return r.IsSuccess ? ApiResult<BackupView>.Success(View(r.Value!, await NamesAsync([r.Value!], ct), await ZoneAsync(ct))) : ApiResult<BackupView>.Fail(r.Refusal!);
    }

    public async Task<ApiResult<BackupRestoredView>> RestoreAsync(string backupId, RestoreBackupRequest request, CancellationToken ct)
    {
        if (await MeAsync() is not { } me)
        {
            return SignIn<BackupRestoredView>();
        }

        var r = await backups.RestoreAsync(backupId, request.ClubName ?? "", me, ct);
        if (!r.IsSuccess)
        {
            return ApiResult<BackupRestoredView>.Fail(r.Refusal!);
        }

        var run = r.Value!;
        BackupView? first = null;
        if (run.PreRestoreBackupId is { } firstId && (await backups.ListAsync(me, ct)).Value?.FirstOrDefault(b => b.Id == firstId) is { } saved)
        {
            first = View(saved, await NamesAsync([saved], ct), await ZoneAsync(ct));
        }

        return ApiResult<BackupRestoredView>.Success(new BackupRestoredView(backupId, first, run.Id, run.State.ToString(), run.Readiness, run.Result));
    }

    public async Task<ApiResult<RestoreStatusView>> GetRestoreAsync(string restoreId, CancellationToken ct)
    {
        if (await MeAsync() is not { } me)
        {
            return SignIn<RestoreStatusView>();
        }

        var r = await backups.GetRestoreAsync(restoreId, me, ct);
        if (!r.IsSuccess)
        {
            return ApiResult<RestoreStatusView>.Fail(r.Refusal!);
        }

        var run = r.Value!;
        var zone = await ZoneAsync(ct);
        return ApiResult<RestoreStatusView>.Success(new RestoreStatusView(run.Id, run.BackupId, run.State.ToString(), run.PreRestoreBackupId,
            run.Readiness, run.Result, TimeZoneInfo.ConvertTime(run.StartedAt, zone), run.FinishedAt is { } f ? TimeZoneInfo.ConvertTime(f, zone) : null));
    }

    public async Task<ApiResult<BackupScheduleView>> GetScheduleAsync(CancellationToken ct)
    {
        if (await MeAsync() is not { } me)
        {
            return SignIn<BackupScheduleView>();
        }

        var r = await backups.GetScheduleAsync(me, ct);
        return r.IsSuccess ? ApiResult<BackupScheduleView>.Success(Schedule(r.Value!, await ZoneAsync(ct))) : ApiResult<BackupScheduleView>.Fail(r.Refusal!);
    }

    public async Task<ApiResult<BackupScheduleView>> SetScheduleAsync(SaveBackupScheduleRequest request, CancellationToken ct)
    {
        if (await MeAsync() is not { } me)
        {
            return SignIn<BackupScheduleView>();
        }

        if (!Enum.TryParse<BackupFrequency>(request.Frequency, ignoreCase: true, out var frequency) || !Enum.IsDefined(frequency))
        {
            return ApiResult<BackupScheduleView>.Fail("backup-schedule", "How often is Daily or Weekly.");
        }

        var r = await backups.SetScheduleAsync(new BackupScheduleDto(frequency, request.Day, request.KeepDays, request.LocalTime,
            string.IsNullOrWhiteSpace(request.TimeZone) ? null : request.TimeZone.Trim()), me, ct);
        return r.IsSuccess ? ApiResult<BackupScheduleView>.Success(Schedule(r.Value!, await ZoneAsync(ct))) : ApiResult<BackupScheduleView>.Fail(r.Refusal!);
    }

    /// <summary>The schedule as it runs: its own time zone or the club's, 03:00 unless it names a time (T264).</summary>
    private BackupScheduleView Schedule(BackupScheduleDto s, TimeZoneInfo clubZone)
    {
        var zone = BackupSchedule.ZoneOf(s, clubZone.Id);
        return new(s.Frequency.ToString(), s.Day, s.KeepDays, TimeZoneInfo.ConvertTime(BackupSchedule.Next(s, zone, clock.GetUtcNow()), zone),
            s.LocalTime ?? BackupSchedule.RunsAt, zone.Id);
    }

    /// <summary>Times are shown in the club's own time zone.</summary>
    private async Task<TimeZoneInfo> ZoneAsync(CancellationToken ct) => Zone((await membership.GetClubSettingsAsync(ct)).TimeZone);

    private static TimeZoneInfo Zone(string id) => TimeZoneInfo.TryFindSystemTimeZoneById(id, out var z) ? z : TimeZoneInfo.Utc;

    private static BackupView View(BackupDto b, IReadOnlyDictionary<PersonId, string> names, TimeZoneInfo zone)
    {
        var who = b.TakenBy is { } p && names.TryGetValue(p, out var n) ? n : "a system admin";
        var how = b.Kind switch
        {
            BackupKind.Scheduled => "Scheduled",
            BackupKind.TakenBy => $"Taken by {who}",
            _ => $"Before a restore by {who}",
        };
        return new BackupView(b.Id, TimeZoneInfo.ConvertTime(b.TakenAt, zone), how, b.Size);
    }

    private async Task<IReadOnlyDictionary<PersonId, string>> NamesAsync(IEnumerable<BackupDto> list, CancellationToken ct)
    {
        var ids = list.Select(b => b.TakenBy).OfType<PersonId>().ToHashSet();
        return ids.Count == 0 ? new Dictionary<PersonId, string>() : (await people.GetManyAsync(ids, ct)).ToDictionary(kv => kv.Key, kv => kv.Value.DisplayName);
    }

    private async Task<PersonId?> MeAsync() => await current.GetPersonIdAsync();

    private static ApiResult<T> SignIn<T>() => ApiResult<T>.Fail("sign-in-required", "Sign in as a system admin first.");
}
