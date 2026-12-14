using GameKnights.Api.Client.Screens;
using GameKnights.Api.Screens;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md, System admin area: Backups (FR-054, T195, T213); system admins only.</summary>
public static class BackupEndpoints
{
    public static IEndpointRouteBuilder MapBackupEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/admin/backups").WithTags("System admins").DisableAntiforgery();

        g.MapGet("", async (BackupsScreen s, CancellationToken ct) => Http.From(await s.ListAsync(ct))).WithName("ListBackups");

        g.MapPost("", async (BackupsScreen s, CancellationToken ct) => Http.From(await s.TakeAsync(ct))).WithName("TakeBackup");

        g.MapPost("/{backupId}/restore", async (string backupId, RestoreBackupRequest request, BackupsScreen s, CancellationToken ct) =>
            Http.From(await s.RestoreAsync(backupId, request, ct))).WithName("RestoreBackup");

        g.MapGet("/restores/{restoreId}", async (string restoreId, BackupsScreen s, CancellationToken ct) =>
            Http.From(await s.GetRestoreAsync(restoreId, ct))).WithName("GetRestoreStatus");

        g.MapGet("/schedule", async (BackupsScreen s, CancellationToken ct) => Http.From(await s.GetScheduleAsync(ct))).WithName("GetBackupSchedule");

        g.MapPut("/schedule", async (SaveBackupScheduleRequest request, BackupsScreen s, CancellationToken ct) =>
            Http.From(await s.SetScheduleAsync(request, ct))).WithName("SetBackupSchedule");

        return app;
    }
}
