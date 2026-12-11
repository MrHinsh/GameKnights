using GameKnights.Stats.Contracts;

namespace GameKnights.Workers;

/// <summary>
/// Stats (T249): every few seconds, recompute the periods that changes marked out of date (tables published, a night
/// imported or cancelled, people merged or a merge undone), or everything when nothing was ever computed. Pages only
/// read what this stored. Safe to run twice.
/// </summary>
public sealed class StatsWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<StatsWorker> log) : BackgroundService
{
    public static TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(e, "Stats recompute failed; will retry.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task<int> TickAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IRecomputeStats>().RecomputeStaleAsync(ct);
    }
}
