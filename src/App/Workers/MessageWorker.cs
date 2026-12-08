using BoardGameClub.Notifications.Application;

namespace BoardGameClub.App.Workers;

/// <summary>Every few seconds: send queued emails (FR-028), away from event delivery.</summary>
public sealed class MessageWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<MessageWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DeliverMessages>().DeliverAsync(50, stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(e, "Message worker tick failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
