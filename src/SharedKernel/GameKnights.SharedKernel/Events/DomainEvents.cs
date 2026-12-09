namespace GameKnights.SharedKernel.Events;

/// <summary>A fact one module publishes for others. "Event" always means this.</summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAt { get; }
}

/// <summary>How a change reached the app; recorded in the audit trail.</summary>
public enum Channel
{
    SignedIn,
    OpenLink,
    Proxy,
    System,
    /// <summary>Brought in by an organiser's club data import.</summary>
    Import,
}

/// <summary>A domain event that Membership writes to the audit trail.</summary>
public interface IAuditableEvent : IDomainEvent
{
    /// <summary>Who did it; null for an open-link change by an unknown person or the system.</summary>
    PersonId? Actor { get; }
    Channel Channel { get; }
    /// <summary>Short action name, e.g. "VotesChanged".</summary>
    string Action { get; }
    /// <summary>What the action was about, e.g. a game night id.</summary>
    string Subject { get; }
    string? Before { get; }
    string? After { get; }
}

/// <summary>Base record for domain events.</summary>
public abstract record DomainEvent : IDomainEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; init; }
}

/// <summary>Saves domain events in the same transaction as the change that raised them.</summary>
public interface IOutbox
{
    void Add(IDomainEvent domainEvent);
}

/// <summary>Handles one kind of domain event. Handlers must be idempotent.</summary>
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
