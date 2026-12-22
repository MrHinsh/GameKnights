using GameKnights.GameNights.Contracts;
using GameKnights.Library.Application;
using GameKnights.Selection.Contracts;

namespace GameKnights.Workers;

/// <summary>
/// Every minute: open each series' next night, close only phases whose close is scheduled (never one the
/// organiser closes by hand), refresh stale BGG games, sync members' BGG collections under a lease and delete feedback a year old. Each step is safe to run twice.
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
        await scope.ServiceProvider.GetRequiredService<IOpenNextNights>().OpenDueAsync(ct);
        await scope.ServiceProvider.GetRequiredService<IAdvanceDuePhases>().AdvanceAsync(ct);
        await scope.ServiceProvider.GetRequiredService<RefreshGames>().RefreshDueAsync(5, ct);
        // Members' BGG collections: queued syncs, retries and the nightly re-read, under the same BGG lease (T236, T240).
        await scope.ServiceProvider.GetRequiredService<GameKnights.Library.Contracts.ISyncMemberCollections>().RunDueAsync(3, ct);
        // Feedback is kept 365 days after it was given (#113, data-model.md Feedback.GivenAt).
        await scope.ServiceProvider.GetRequiredService<GameKnights.People.Contracts.IPurgeAppFeedback>().PurgeAsync(ct);
    }
}
