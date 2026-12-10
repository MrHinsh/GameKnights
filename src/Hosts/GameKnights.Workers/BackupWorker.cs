using GameKnights.Membership.Contracts;

namespace GameKnights.Workers;

/// <summary>
/// Scheduled backups (T213, FR-054): every quarter hour, take the backup the system admin's schedule says is due if it
/// has not been taken, and remove backups past the kept period. Safe to run twice.
/// </summary>
public sealed class BackupWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<BackupWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IManageBackups>().RunDueAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(e, "Scheduled backup failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
