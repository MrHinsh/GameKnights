using System.Reflection;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;

namespace GameKnights.Tests.Integration;

/// <summary>
/// Every domain event handler records what it handled in its own capability's inbox, so a
/// redelivered event is not handled twice. A handler with no inbox would be handled again.
/// </summary>
public sealed class InboxContextTests
{
    private static readonly Assembly[] Capabilities = typeof(GameKnights.Host.Persistence.Database).Assembly
        .GetReferencedAssemblies()
        .Concat(typeof(OutboxDispatcher).Assembly.GetReferencedAssemblies())
        .Where(a => a.Name!.StartsWith("GameKnights.", StringComparison.Ordinal))
        .Select(Assembly.Load)
        .SelectMany(a => a.GetReferencedAssemblies().Where(r => r.Name!.StartsWith("GameKnights.", StringComparison.Ordinal)).Select(Assembly.Load).Append(a))
        .Distinct()
        .ToArray();

    private static readonly Type[] Contexts = Capabilities
        .SelectMany(a => a.GetTypes())
        .Where(t => !t.IsAbstract && typeof(OutboxDbContextBase).IsAssignableFrom(t))
        .ToArray();

    [Fact]
    public void Every_handler_has_its_capabilitys_inbox()
    {
        var handlers = Capabilities
            .SelectMany(a => a.GetTypes())
            .Where(t => !t.IsAbstract && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)))
            .ToArray();

        Assert.NotEmpty(handlers);
        Assert.NotEmpty(Contexts);
        var withoutInbox = handlers.Where(h => OutboxDispatcher.InboxContextFor(Contexts, h) is null).Select(h => h.FullName).ToArray();
        Assert.Empty(withoutInbox);
    }
}
