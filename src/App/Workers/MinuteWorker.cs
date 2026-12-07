using BoardGameClub.Games.Application;
using BoardGameClub.Selection.Contracts;

namespace BoardGameClub.App.Workers;

/// <summary>
/// Every minute: advance due phases (safe to run twice) and refresh stale BGG games under a lease.
/// </summary>
public sealed class MinuteWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<MinuteWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        do
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(e, "Minute worker tick failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task TickAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAdvanceDuePhases>().AdvanceAsync(ct);
        await scope.ServiceProvider.GetRequiredService<RefreshGames>().RefreshDueAsync(5, ct);
    }
}
