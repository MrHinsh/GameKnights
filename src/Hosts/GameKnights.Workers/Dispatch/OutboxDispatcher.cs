using System.Collections.Concurrent;
using System.Text.Json;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Workers.Dispatch;

/// <summary>
/// Delivers each module's outbox, in commit order, to every handler of the event, at least once.
/// Each handler records what it processed in its own module's inbox, in its own transaction,
/// so redelivery does nothing.
/// </summary>
public sealed class OutboxDispatcher(IServiceScopeFactory scopes, OutboxContexts contexts, ILogger<OutboxDispatcher> log) : IDisposable
{
    private static readonly ConcurrentDictionary<string, Type?> Types = new();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    /// <summary>Deliver everything pending, repeating until no module has anything left.</summary>
    public async Task<int> DispatchPendingAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var total = 0;
            for (var pass = 0; pass < 20; pass++)
            {
                var delivered = 0;
                foreach (var contextType in contexts.Types)
                {
                    delivered += await DispatchModuleAsync(contextType, ct);
                }

                total += delivered;
                if (delivered == 0)
                {
                    break;
                }
            }

            return total;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<int> DispatchModuleAsync(Type contextType, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = (OutboxDbContextBase)scope.ServiceProvider.GetRequiredService(contextType);
        var pending = await db.Outbox.Where(m => m.DispatchedAt == null).OrderBy(m => m.Id).Take(100).ToListAsync(ct);
        var delivered = 0;
        foreach (var message in pending)
        {
            var type = Types.GetOrAdd(message.Type, Type.GetType);
            if (type is null)
            {
                log.LogError("Unknown domain event type {Type}; leaving it undelivered.", message.Type);
                break;
            }

            var domainEvent = (IDomainEvent)JsonSerializer.Deserialize(message.Payload, type, OutboxDbContextBase.JsonOptions)!;
            // Handlers see where the change came from (T263): the audit trail records it.
            var origin = OriginContext.Current;
            OriginContext.Current = OutboxDbContextBase.OriginOf(message.Payload);
            try
            {
                await DeliverAsync(domainEvent, type, ct);
            }
            catch (Exception e)
            {
                // Keep commit order: stop this module and retry on the next pass.
                log.LogError(e, "Handling {Event} {EventId} failed; will retry.", type.Name, message.EventId);
                break;
            }
            finally
            {
                OriginContext.Current = origin;
            }

            message.DispatchedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            delivered++;
        }

        return delivered;
    }

    private async Task DeliverAsync(IDomainEvent domainEvent, Type type, CancellationToken ct)
    {
        var eventTypes = new[] { type }.Concat(type.GetInterfaces().Where(i => typeof(IDomainEvent).IsAssignableFrom(i) && i != typeof(IDomainEvent)));
        foreach (var eventType in eventTypes)
        {
            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
            int count;
            using (var probe = scopes.CreateScope())
            {
                count = probe.ServiceProvider.GetServices(handlerType).Count();
            }

            for (var i = 0; i < count; i++)
            {
                using var scope = scopes.CreateScope();
                var handler = scope.ServiceProvider.GetServices(handlerType).ElementAt(i)!;
                var handlerName = handler.GetType().FullName!;
                var inbox = InboxFor(scope.ServiceProvider, handler.GetType());
                if (inbox is not null)
                {
                    if (await inbox.Inbox.AnyAsync(r => r.EventId == domainEvent.EventId && r.Handler == handlerName, ct))
                    {
                        continue;
                    }

                    // Added before the handler runs, so the handler's own save commits it too.
                    inbox.Inbox.Add(new InboxRecord { EventId = domainEvent.EventId, Handler = handlerName, ProcessedAt = DateTimeOffset.UtcNow });
                }

                var method = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!;
                await (Task)method.Invoke(handler, [domainEvent, ct])!;
                if (inbox is not null)
                {
                    await inbox.SaveChangesAsync(ct);
                }
            }
        }
    }

    /// <summary>The handler's own capability DbContext: the context in the same assembly as the handler.</summary>
    private OutboxDbContextBase? InboxFor(IServiceProvider services, Type handler) =>
        InboxContextFor(contexts.Types, handler) is { } contextType
            ? (OutboxDbContextBase)services.GetRequiredService(contextType)
            : null;

    /// <summary>Each capability is one assembly holding both its handlers and its DbContext.</summary>
    public static Type? InboxContextFor(IReadOnlyList<Type> contextTypes, Type handler) =>
        contextTypes.FirstOrDefault(t => t.Assembly == handler.Assembly);
}

/// <summary>Every module's DbContext with an outbox, in dependency order; the host lists them as it adds them.</summary>
public sealed record OutboxContexts(IReadOnlyList<Type> Types);

/// <summary>Runs the dispatcher continuously in the app.</summary>
public sealed class OutboxDispatcherService(OutboxDispatcher dispatcher, ILogger<OutboxDispatcherService> log) : BackgroundService
{
    public static TimeSpan Interval { get; set; } = TimeSpan.FromMilliseconds(500);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await dispatcher.DispatchPendingAsync(stoppingToken);
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(e, "Outbox dispatch failed.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}
