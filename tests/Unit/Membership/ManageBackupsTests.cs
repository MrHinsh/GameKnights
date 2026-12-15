using System.Text;
using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>
/// FR-054, T195, T213 (board 29): system admins see, take and restore backups and set the schedule; a restore needs the
/// club's name and takes a backup first, so nothing is lost; the schedule takes what is due and removes backups past
/// the kept period, never the newest; each action is audited; anyone else is refused.
/// </summary>
public class ManageBackupsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero));
    private readonly Admins admins = new();
    private readonly Shelf shelf = new();
    private readonly ClubFile db = new() { Content = "tonight" };
    private readonly FakeMembership membership = new()
    {
        Settings = new ClubSettingsDto(
            "South Side Board Games", "The Hall", new TimeOnly(23, 0), "Europe/London", 4, 6, 15,
            new BordaWeights(3, 2, 1, 0.5m), 3, 3, true, PhaseSchedule: ""),
    };

    private ManageBackups Backups => new(admins, membership, shelf, db, clock);

    private PersonId Person(bool admin)
    {
        var id = PersonId.New();
        var m = ClubMembership.Join(id, Role.Organiser, clock.GetUtcNow());
        if (admin)
        {
            m.MakeSystemAdmin();
        }

        admins.Members[id] = m;
        return id;
    }

    [Fact]
    public async Task A_system_admin_takes_a_backup_now_and_sees_it_listed_as_taken_by_them()
    {
        var alex = Person(admin: true);

        var taken = (await Backups.TakeAsync(alex, Ct)).Value!;

        Assert.Equal(BackupKind.TakenBy, taken.Kind);
        Assert.Equal(alex, taken.TakenBy);
        Assert.Equal(clock.GetUtcNow(), taken.TakenAt);
        Assert.Equal("tonight", shelf.Text(taken.Id));
        Assert.Equal(taken, Assert.Single((await Backups.ListAsync(alex, Ct)).Value!));
        Assert.Equal(alex, Assert.Single(admins.Events.OfType<BackupTaken>()).Actor);
    }

    [Fact]
    public async Task Someone_who_is_not_a_system_admin_is_refused_everything()
    {
        var blair = Person(admin: false);

        Assert.Equal("not-system-admin", (await Backups.ListAsync(blair, Ct)).Refusal!.Code);
        Assert.Equal("not-system-admin", (await Backups.TakeAsync(blair, Ct)).Refusal!.Code);
        Assert.Equal("not-system-admin", (await Backups.RestoreAsync("x", "South Side Board Games", blair, Ct)).Refusal!.Code);
        Assert.Equal("not-system-admin", (await Backups.GetScheduleAsync(blair, Ct)).Refusal!.Code);
        Assert.Equal("not-system-admin", (await Backups.SetScheduleAsync(BackupSchedule.Default, blair, Ct)).Refusal!.Code);
        Assert.Empty(shelf.Files);
    }

    [Fact]
    public async Task A_restore_with_the_wrong_club_name_is_refused_and_changes_nothing()
    {
        var alex = Person(admin: true);
        var taken = (await Backups.TakeAsync(alex, Ct)).Value!;
        db.Content = "later";

        Assert.Equal("club-name-mismatch", (await Backups.RestoreAsync(taken.Id, "South Side Board", alex, Ct)).Refusal!.Code);
        Assert.Equal("later", db.Content);
        Assert.Single(shelf.Files);
    }

    [Fact]
    public async Task A_restore_takes_a_backup_of_the_site_as_it_is_first_then_puts_the_old_one_back_audited_after()
    {
        var alex = Person(admin: true);
        var old = (await Backups.TakeAsync(alex, Ct)).Value!;
        clock.Advance(TimeSpan.FromHours(1));
        db.Content = "later";
        admins.Events.Clear();
        var savesAtReplace = -1;
        db.OnReplace = () => savesAtReplace = admins.Saves;

        var run = (await Backups.RestoreAsync(old.Id, " south side board games ", alex, Ct)).Value!;
        var first = (await Backups.ListAsync(alex, Ct)).Value!.Single(b => b.Id == run.PreRestoreBackupId);

        Assert.Equal(RecoveryState.Ready, run.State);
        Assert.Equal(run, (await Backups.GetRestoreAsync(run.Id, alex, Ct)).Value);
        Assert.Equal("tonight", db.Content);
        Assert.Equal(BackupKind.BeforeRestore, first.Kind);
        Assert.Equal("later", shelf.Text(first.Id));
        var restored = Assert.Single(admins.Events.OfType<BackupRestored>());
        Assert.Equal((old.Id, first.Id), (restored.After, restored.Before));
        Assert.Equal(BackupKind.BeforeRestore, Assert.Single(admins.Events.OfType<BackupTaken>()).Kind);
        // Both entries are written after the restore, so the restored audit trail keeps them.
        Assert.True(admins.Saves > savesAtReplace && savesAtReplace >= 0);
    }

    [Fact]
    public async Task An_unknown_backup_is_not_found()
    {
        var alex = Person(admin: true);

        Assert.Equal("backup-not-found", (await Backups.RestoreAsync("backup-20260101T030000000Z-scheduled.db", "South Side Board Games", alex, Ct)).Refusal!.Code);
        Assert.Equal("backup-not-found", (await Backups.RestoreAsync("../club.db", "South Side Board Games", alex, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task The_schedule_starts_weekly_on_tuesday_at_three_club_time_kept_30_days_and_a_change_is_saved_and_audited()
    {
        var alex = Person(admin: true);
        Assert.Equal(new BackupScheduleDto(BackupFrequency.Weekly, DayOfWeek.Tuesday, 30), (await Backups.GetScheduleAsync(alex, Ct)).Value);

        var daily = new BackupScheduleDto(BackupFrequency.Daily, DayOfWeek.Tuesday, 30, new TimeOnly(2, 30), "Europe/London");
        Assert.Equal(daily, (await Backups.SetScheduleAsync(daily, alex, Ct)).Value);

        Assert.Equal(daily, (await Backups.GetScheduleAsync(alex, Ct)).Value);
        var changed = Assert.Single(admins.Events.OfType<BackupScheduleChanged>());
        Assert.Equal(("Weekly on Tuesday at 03:00 club time, kept 30 days", "Daily at 02:30 Europe/London, kept 30 days"), (changed.Before, changed.After));
        Assert.Empty((await Backups.ListAsync(alex, Ct)).Value!);
        Assert.Equal("backup-keep-days", (await Backups.SetScheduleAsync(daily with { KeepDays = 0 }, alex, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task The_schedule_takes_the_backup_that_is_due_once()
    {
        await Backups.SetScheduleAsync(new BackupScheduleDto(BackupFrequency.Daily, DayOfWeek.Tuesday, 30), Person(admin: true), Ct);
        admins.Events.Clear();
        await Backups.RunDueAsync(Ct);
        await Backups.RunDueAsync(Ct);

        var only = Assert.Single(shelf.Files, f => f.Key.StartsWith("backup-", StringComparison.Ordinal));
        Assert.Contains("-scheduled.db", only.Key, StringComparison.Ordinal);
        Assert.Null(Assert.Single(admins.Events.OfType<BackupTaken>()).Actor);

        // The next day after 03:00 UTC another is due.
        clock.Advance(TimeSpan.FromHours(10));
        await Backups.RunDueAsync(Ct);
        Assert.Equal(2, shelf.Files.Count(f => f.Key.StartsWith("backup-", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Weekly_backups_run_on_the_chosen_day_at_three_in_the_morning()
    {
        var weekly = new BackupScheduleDto(BackupFrequency.Weekly, DayOfWeek.Tuesday, 30);
        // Thursday 10 December 2026, 18:00: the last due was Tuesday 8 December 03:00, the next Tuesday 15 December 03:00.
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 3, 0, 0, TimeSpan.Zero), BackupSchedule.LastDue(weekly, clock.GetUtcNow()));
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 3, 0, 0, TimeSpan.Zero), BackupSchedule.Next(weekly, clock.GetUtcNow()));
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 3, 0, 0, TimeSpan.Zero), BackupSchedule.Next(BackupSchedule.Default, clock.GetUtcNow()));
    }

    [Fact]
    public void A_backup_runs_at_the_local_time_in_its_time_zone_and_once_across_daylight_saving()
    {
        var london = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
        var sunday = new BackupScheduleDto(BackupFrequency.Weekly, DayOfWeek.Sunday, 30, new TimeOnly(1, 30));

        // Summer: 03:00 in London is 02:00 UTC.
        var weekly = new BackupScheduleDto(BackupFrequency.Weekly, DayOfWeek.Tuesday, 30);
        Assert.Equal(new DateTimeOffset(2026, 7, 7, 2, 0, 0, TimeSpan.Zero), BackupSchedule.Next(weekly, london, new DateTimeOffset(2026, 7, 6, 12, 0, 0, TimeSpan.Zero)));

        // Clocks go forward on 29 March 2026 at 01:00: 01:30 never happens, so it runs at 02:00 BST, 01:00 UTC.
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 0, 0, TimeSpan.Zero), BackupSchedule.Next(sunday, london, new DateTimeOffset(2026, 3, 28, 12, 0, 0, TimeSpan.Zero)));

        // Clocks go back on 25 October 2026: 01:30 happens twice; it runs once, at the first (00:30 UTC), and the second
        // 01:30 (01:30 UTC) finds that one already due, so nothing runs twice.
        var first = new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero);
        Assert.Equal(first, BackupSchedule.Next(sunday, london, new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero)));
        Assert.Equal(first, BackupSchedule.LastDue(sunday, london, new DateTimeOffset(2026, 10, 25, 1, 45, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 1, 30, 0, TimeSpan.Zero), BackupSchedule.Next(sunday, london, first));
    }

    [Fact]
    public async Task An_unknown_time_zone_is_refused()
    {
        var alex = Person(admin: true);

        Assert.Equal("backup-time-zone", (await Backups.SetScheduleAsync(BackupSchedule.Default with { TimeZone = "Mars/Olympus" }, alex, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task A_restore_whose_data_cannot_be_readied_puts_the_site_back_as_it_was_and_says_so()
    {
        var alex = Person(admin: true);
        var old = (await Backups.TakeAsync(alex, Ct)).Value!;
        clock.Advance(TimeSpan.FromHours(1));
        db.Content = "later";
        var host = new FailingHost();

        var run = (await new ManageBackups(admins, membership, shelf, db, clock, host).RestoreAsync(old.Id, "South Side Board Games", alex, Ct)).Value!;

        Assert.Equal(RecoveryState.Failed, run.State);
        Assert.Equal("later", db.Content);
        Assert.Contains("nothing was lost", run.Result, StringComparison.Ordinal);
        Assert.Equal(0, host.InMaintenance);
        Assert.Equal(old.Id, Assert.Single(admins.Events.OfType<BackupRestoreFailed>()).BackupId);
        Assert.Equal(run, (await Backups.GetRestoreAsync(run.Id, alex, Ct)).Value);
        Assert.Equal("restore-not-found", (await Backups.GetRestoreAsync("../schedule", alex, Ct)).Refusal!.Code);
    }

    private sealed class FailingHost : IRecoveryHost
    {
        private int _verified;

        public int InMaintenance { get; private set; }

        public Task<IAsyncDisposable> EnterMaintenanceAsync(CancellationToken ct)
        {
            InMaintenance++;
            return Task.FromResult<IAsyncDisposable>(new Leave(this));
        }

        public Task<bool?> KeepsAccessAsync(Stream backup, PersonId person, CancellationToken ct) => Task.FromResult<bool?>(true);

        // The restored data fails its check; putting the old data back passes.
        public Task<string> VerifyAsync(CancellationToken ct) =>
            ++_verified == 1 ? throw new InvalidOperationException("not a club database") : Task.FromResult("ok");

        private sealed class Leave(FailingHost host) : IAsyncDisposable
        {
            public ValueTask DisposeAsync()
            {
                host.InMaintenance--;
                return ValueTask.CompletedTask;
            }
        }
    }

    [Fact]
    public async Task Backups_past_the_kept_period_are_removed_but_the_newest_always_stays()
    {
        var alex = Person(admin: true);
        await Backups.SetScheduleAsync(new BackupScheduleDto(BackupFrequency.Daily, DayOfWeek.Monday, 2), alex, Ct);
        var old = (await Backups.TakeAsync(alex, Ct)).Value!;
        clock.Advance(TimeSpan.FromDays(5));

        await Backups.RunDueAsync(Ct);

        Assert.DoesNotContain(old.Id, shelf.Files.Keys);
        Assert.Equal(old.Id, Assert.Single(admins.Events.OfType<BackupRemoved>()).BackupId);
        Assert.Single(shelf.Files.Keys, k => k.StartsWith("backup-", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_backup_name_says_when_how_and_by_whom()
    {
        var alex = Person(admin: true);
        var taken = (await Backups.TakeAsync(alex, Ct)).Value!;

        Assert.Matches(@"^backup-20261210T180000000Z-taken-[0-9a-f]{32}\.db$", taken.Id);
        Assert.Null(ManageBackupsParse("schedule.json"));
        Assert.Equal(BackupKind.BeforeRestore, ManageBackupsParse($"backup-20261210T180000000Z-before-restore-{alex.Value:N}.db")!.Kind);
    }

    private static BackupDto? ManageBackupsParse(string name) => ManageBackups.Parse(name, 0);

    private sealed class Admins : ISystemAdminStore, IOutbox
    {
        public Dictionary<PersonId, ClubMembership> Members { get; } = [];
        public List<IDomainEvent> Events { get; } = [];
        public int Saves { get; private set; }

        public Task<IReadOnlyList<ClubMembership>> GetSystemAdminsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ClubMembership>>([.. Members.Values.Where(m => m.IsSystemAdmin)]);

        public Task<ClubMembership?> GetMembershipAsync(PersonId person, CancellationToken ct) =>
            Task.FromResult(Members.GetValueOrDefault(person));

        public IOutbox Outbox => this;

        public void Add(IDomainEvent domainEvent) => Events.Add(domainEvent);

        public Task SaveAsync(CancellationToken ct)
        {
            Saves++;
            return Task.CompletedTask;
        }
    }

    private sealed class Shelf : IBackupStore
    {
        public Dictionary<string, byte[]> Files { get; } = [];

        public string Text(string name) => Encoding.UTF8.GetString(Files[name]);

        public async Task SaveAsync(string name, Stream content, CancellationToken ct)
        {
            using var m = new MemoryStream();
            await content.CopyToAsync(m, ct);
            Files[name] = m.ToArray();
        }

        public Task<IReadOnlyList<StoredBackup>> ListAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<StoredBackup>>([.. Files.Select(f => new StoredBackup(f.Key, f.Value.Length))]);

        public Task<Stream?> OpenAsync(string name, CancellationToken ct) =>
            Task.FromResult<Stream?>(Files.TryGetValue(name, out var b) ? new MemoryStream(b) : null);

        public Task DeleteAsync(string name, CancellationToken ct)
        {
            Files.Remove(name);
            return Task.CompletedTask;
        }
    }

    private sealed class ClubFile : IClubDatabase
    {
        public string Content { get; set; } = "";
        public Action? OnReplace { get; set; }

        public bool CanCopy => true;

        public async Task CopyToAsync(Stream destination, CancellationToken ct) =>
            await destination.WriteAsync(Encoding.UTF8.GetBytes(Content), ct);

        public async Task ReplaceWithAsync(Stream source, CancellationToken ct)
        {
            using var r = new StreamReader(source);
            Content = await r.ReadToEndAsync(ct);
            OnReplace?.Invoke();
        }
    }
}
