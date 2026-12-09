using BoardGameClub.App.Workers;
using BoardGameClub.Notifications.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BoardGameClub.Tests.E2E;

/// <summary>The background workers' queries run on SQLite, the database a deployment uses.</summary>
[Collection(AppCollection.Name)]
public class WorkersOnSqliteTests(RunningApp app)
{
    [Fact]
    public async Task The_message_worker_can_read_pending_messages()
    {
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DeliverMessages>().DeliverAsync(50, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_minute_worker_can_run_a_tick()
    {
        var worker = app.Services.GetServices<IHostedService>().OfType<MinuteWorker>().Single();
        await worker.TickAsync(TestContext.Current.CancellationToken);
    }
}
