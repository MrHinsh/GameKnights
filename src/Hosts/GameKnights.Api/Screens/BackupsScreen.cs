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
        return r.IsSuccess
            ? ApiResult<BackupRestoredView>.Success(new BackupRestoredView(backupId, View(r.Value!, await NamesAsync([r.Value!], ct), await ZoneAsync(ct))))
            : ApiResult<BackupRestoredView>.Fail(r.Refusal!);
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

        var r = await backups.SetScheduleAsync(new BackupScheduleDto(frequency, request.Day, request.KeepDays), me, ct);
        return r.IsSuccess ? ApiResult<BackupScheduleView>.Success(Schedule(r.Value!, await ZoneAsync(ct))) : ApiResult<BackupScheduleView>.Fail(r.Refusal!);
    }

    private BackupScheduleView Schedule(BackupScheduleDto s, TimeZoneInfo zone) =>
        new(s.Frequency.ToString(), s.Day, s.KeepDays, TimeZoneInfo.ConvertTime(BackupSchedule.Next(s, clock.GetUtcNow()), zone));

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
