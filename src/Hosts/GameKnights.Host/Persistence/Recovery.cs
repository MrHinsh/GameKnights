using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameKnights.Host.Persistence;

/// <summary>
/// Maintenance while a backup is restored (FR-054b, T264): nothing is saved to the club's data until it ends, so no
/// change made during the restore is lost or half-applied. One per running app.
/// </summary>
public sealed class Maintenance
{
    private static readonly AsyncLocal<bool> Readying = new();
    private int _depth;

    /// <summary>On, unless this flow is the restore readying its own data (the upgrade steps, #117).</summary>
    public bool IsOn => Volatile.Read(ref _depth) > 0 && !Readying.Value;

    /// <summary>Lets the restore's own upgrade steps save while every other write waits.</summary>
    public async Task ReadyRestoredDataAsync(Func<Task> ready)
    {
        Readying.Value = true;
        try
        {
            await ready();
        }
        finally
        {
            Readying.Value = false;
        }
    }

    public IAsyncDisposable Enter()
    {
        Interlocked.Increment(ref _depth);
        return new Leave(this);
    }

    private sealed class Leave(Maintenance maintenance) : IAsyncDisposable
    {
        private int _left;

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _left, 1) == 0)
            {
                Interlocked.Decrement(ref maintenance._depth);
            }

            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>
/// Refuses every save while <see cref="Maintenance"/> is on: screens, the API, the MCP tools and the workers alike. A bulk
/// delete or update (ExecuteDelete, ExecuteUpdate) runs without SaveChanges, so it is refused as its command starts.
/// </summary>
public sealed class MaintenanceWrites(Maintenance maintenance) : SaveChangesInterceptor, IDbCommandInterceptor
{
    private bool Refuses(CommandEventData command) =>
        (command.CommandSource is CommandSource.ExecuteDelete or CommandSource.ExecuteUpdate) && maintenance.IsOn;

    public InterceptionResult<int> NonQueryExecuting(System.Data.Common.DbCommand command, CommandEventData eventData, InterceptionResult<int> result) =>
        Refuses(eventData) ? throw new InvalidOperationException(Message) : result;

    public ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(System.Data.Common.DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        Refuses(eventData) ? throw new InvalidOperationException(Message) : ValueTask.FromResult(result);

    public const string Message = "The club is being restored from a backup; changes are paused until it is ready.";

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
        maintenance.IsOn ? throw new InvalidOperationException(Message) : result;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        maintenance.IsOn ? throw new InvalidOperationException(Message) : ValueTask.FromResult(result);
}

/// <summary>
/// The host's part in a restore (T264): maintenance, then readying the restored data. An older backup is migrated to
/// this version, and messages its outboxes had not sent when it was taken stay pending for the handlers that change the
/// club's data, while each handler that messages people (<see cref="GameKnights.SharedKernel.Events.IMessagesPeople"/>)
/// is marked as having handled them, since the site told people after the backup and before the restore: members are
/// not emailed twice (#120 FR-008).
/// </summary>
public sealed class RecoveryHost(Maintenance maintenance, IServiceProvider services, TimeProvider clock) : IRecoveryHost
{
    public Task<IAsyncDisposable> EnterMaintenanceAsync(CancellationToken ct) => Task.FromResult(maintenance.Enter());

    /// <summary>Reads the backup's own memberships, in a copy of it, never the live file.</summary>
    public async Task<bool?> KeepsAccessAsync(Stream backup, GameKnights.SharedKernel.PersonId person, CancellationToken ct)
    {
        var file = Path.Combine(Path.GetTempPath(), $"club-preflight-{Guid.NewGuid():N}.db");
        try
        {
            await using (var write = File.Create(file))
            {
                await backup.CopyToAsync(write, ct);
            }

            await using var db = new Microsoft.Data.Sqlite.SqliteConnection(
                new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = file, Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            await db.OpenAsync(ct);
            await using var has = db.CreateCommand();
            has.CommandText = "SELECT COUNT(*) FROM pragma_table_info('membership_Membership') WHERE name = 'IsSystemAdmin'";
            if (Convert.ToInt64(await has.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture) == 0)
            {
                return null;
            }

            await using var admin = db.CreateCommand();
            admin.CommandText = "SELECT COUNT(*) FROM membership_Membership WHERE upper(PersonId) = $p AND IsSystemAdmin = 1";
            admin.Parameters.AddWithValue("$p", person.Value.ToString().ToUpperInvariant());
            return Convert.ToInt64(await admin.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture) > 0;
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            // Not a database this check can read: the restore's own checks decide.
            return null;
        }
        finally
        {
            File.Delete(file);
        }
    }

    public async Task<string> VerifyAsync(CancellationToken ct)
    {
        await Database.EnsureCreatedAsync(services, ct);
        using (var scope = services.CreateScope())
        {
            foreach (var type in Database.ModuleContexts)
            {
                var db = (OutboxDbContextBase)scope.ServiceProvider.GetRequiredService(type);
                if ((await db.Database.GetPendingMigrationsAsync(ct)).Any())
                {
                    throw new InvalidOperationException($"{db.Schema} is not up to date after the restore.");
                }
            }
        }

        // A backup from an older version fills what it lacks as a start-up would (#117: the club's defaults are copied
        // from Membership into their owners), so the next save never writes built-in defaults over the restored ones.
        // The steps run while the backup's messages are still pending, so a step that reads them (#120 FR-006) works.
        // Then every pending message stays pending, so the handlers that change the club's data still run, and only the
        // handlers that message people are marked handled: the site told people after the backup (#120 FR-008).
        var (heldBack, pending) = (0, 0);
        await maintenance.ReadyRestoredDataAsync(async () =>
        {
            int steps;
            using (var count = services.CreateScope())
            {
                steps = count.ServiceProvider.GetServices<GameKnights.SharedKernel.Application.IUpgradeStep>().Count();
            }

            for (var i = 0; i < steps; i++)
            {
                using var step = services.CreateScope();
                await step.ServiceProvider.GetServices<GameKnights.SharedKernel.Application.IUpgradeStep>().ElementAt(i).RunAsync(ct);
            }

            (heldBack, pending) = await HoldBackFromPeopleAsync(ct);
        });

        return $"All {Database.ModuleContexts.Count} parts of the club are up to date; {heldBack} message(s) to people waiting in the backup were held back from people, "
            + $"and {pending} waiting change(s) will still be delivered.";
    }

    /// <summary>
    /// For every message pending in every module, records each handler of it that messages people as having handled
    /// it, in that handler's own inbox, as the dispatcher would; the message stays pending for every other handler.
    /// </summary>
    private async Task<(int HeldBack, int Pending)> HoldBackFromPeopleAsync(CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var contexts = scope.ServiceProvider.GetRequiredService<GameKnights.Workers.Dispatch.OutboxContexts>().Types;
        var now = clock.GetUtcNow();
        var (heldBack, pending) = (0, 0);
        var touched = new HashSet<OutboxDbContextBase>();
        foreach (var type in Database.ModuleContexts)
        {
            var db = (OutboxDbContextBase)scope.ServiceProvider.GetRequiredService(type);
            foreach (var message in await db.Outbox.Where(m => m.DispatchedAt == null).ToListAsync(ct))
            {
                pending++;
                if (Type.GetType(message.Type) is not { } eventType)
                {
                    continue;
                }

                var eventTypes = new[] { eventType }.Concat(eventType.GetInterfaces()
                    .Where(i => typeof(GameKnights.SharedKernel.Events.IDomainEvent).IsAssignableFrom(i) && i != typeof(GameKnights.SharedKernel.Events.IDomainEvent)));
                foreach (var handler in eventTypes
                    .SelectMany(e => scope.ServiceProvider.GetServices(typeof(GameKnights.SharedKernel.Events.IDomainEventHandler<>).MakeGenericType(e)))
                    .OfType<GameKnights.SharedKernel.Events.IMessagesPeople>())
                {
                    var name = handler.GetType().FullName!;
                    if (GameKnights.Workers.Dispatch.OutboxDispatcher.InboxContextFor(contexts, handler.GetType()) is not { } inboxType)
                    {
                        continue;
                    }

                    var inbox = (OutboxDbContextBase)scope.ServiceProvider.GetRequiredService(inboxType);
                    if (inbox.Inbox.Local.Any(r => r.EventId == message.EventId && r.Handler == name)
                        || await inbox.Inbox.AnyAsync(r => r.EventId == message.EventId && r.Handler == name, ct))
                    {
                        continue;
                    }

                    inbox.Inbox.Add(new InboxRecord { EventId = message.EventId, Handler = name, ProcessedAt = now });
                    touched.Add(inbox);
                    heldBack++;
                }
            }
        }

        foreach (var inbox in touched)
        {
            await inbox.SaveChangesAsync(ct);
        }

        return (heldBack, pending);
    }
}

/// <summary>While a restore runs, changes through the API and the MCP server are answered 503 with a reason.</summary>
public static class MaintenanceAnswers
{
    public static IApplicationBuilder UseMaintenanceAnswers(this IApplicationBuilder app)
    {
        var maintenance = app.ApplicationServices.GetRequiredService<Maintenance>();
        return app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (!maintenance.IsOn || HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)
                || !(path.StartsWithSegments("/api") || path.StartsWithSegments("/mcp")))
            {
                await next(context);
                return;
            }

            context.Response.Headers.RetryAfter = "10";
            await Results.Problem(title: "Restoring", detail: MaintenanceWrites.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable, extensions: new Dictionary<string, object?> { ["code"] = "restoring" })
                .ExecuteAsync(context);
        });
    }
}
