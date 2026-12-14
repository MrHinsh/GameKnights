using System.Net;
using GameKnights.Api.Client.Screens;

namespace GameKnights.Tests.Api.Club;

/// <summary>
/// A restore over HTTP (FR-054, FR-054b, T264): confirmed by the club's exact name, a backup of the site as it is taken
/// first, the club's data put back as it was in the backup and migrated, and a restore run whose status is read back by
/// its restoreId. Its own club, as a restore replaces everything.
/// </summary>
public sealed class BackupRestoreTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("POST", "/api/admin/backups/{backupId}/restore")]
    [Covers("GET", "/api/admin/backups/restores/{restoreId}")]
    public async Task A_system_admin_restores_a_backup_and_follows_the_restore_to_ready()
    {
        var backup = await app.SystemAdmin.Post("/api/admin/backups").Ok<BackupView>();
        await app.Organiser.Post("/api/people/name-only", new { name = "Added After" }).Ok<MembersView>();

        await app.SystemAdmin.Post($"/api/admin/backups/{backup.Id}/restore", new { clubName = "Not the club" })
            .Refused(HttpStatusCode.BadRequest, "club-name-mismatch");
        var restored = await app.SystemAdmin.Post($"/api/admin/backups/{backup.Id}/restore", new { clubName = "sample board game club" })
            .Ok<BackupRestoredView>();

        Assert.Equal("Ready", restored.State);
        Assert.Equal(backup.Id, restored.Restored);
        Assert.NotNull(restored.SavedFirst);
        Assert.StartsWith("Before a restore by", restored.SavedFirst!.How, StringComparison.Ordinal);
        Assert.Contains("up to date", restored.Readiness, StringComparison.Ordinal);

        // The club is as it was in the backup: the member added after it is gone, and the site still answers writes.
        var members = await app.Organiser.Get("/api/members").Ok<MembersView>();
        Assert.DoesNotContain(members.NameOnly, m => m.Name == "Added After");
        await app.Organiser.Post("/api/people/name-only", new { name = "Added Later" }).Ok<MembersView>();

        // Nothing was lost: the site as it was before the restore is a backup that can be restored.
        var list = await app.SystemAdmin.Get("/api/admin/backups").Ok<BackupsView>();
        Assert.Contains(list.Backups, b => b.Id == restored.SavedFirst.Id);

        var status = await app.SystemAdmin.Get($"/api/admin/backups/restores/{restored.RestoreId}").Ok<RestoreStatusView>();
        Assert.Equal(("Ready", backup.Id, restored.SavedFirst.Id), (status.State, status.Restored, status.SavedFirst));
        Assert.NotNull(status.FinishedAt);

        await app.SystemAdmin.Get($"/api/admin/backups/restores/{new string('0', 32)}").Refused(HttpStatusCode.NotFound, "restore-not-found");
        foreach (var who in new[] { app.PlainOrganiser, app.Member, app.Anonymous })
        {
            await who.Get($"/api/admin/backups/restores/{restored.RestoreId}").Forbidden();
        }

        // Preflight: someone made a system admin after the backup was taken could not manage the site once it is
        // restored, so they are refused before anything changes.
        var mine = await app.SystemAdmin.Post("/api/admin/backups").Ok<BackupView>();
        await app.SystemAdmin.Put($"/api/admin/system-admins/{app.Blair.Value}").Ok();
        await app.PlainOrganiser.Post($"/api/admin/backups/{mine.Id}/restore", new { clubName = "Sample Board Game Club" })
            .Refused(HttpStatusCode.Conflict, "restore-loses-access");
    }
}
