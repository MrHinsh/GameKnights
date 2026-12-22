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

/// <summary>
/// Where a change came from (FR-031a, T263): a screen, the HTTP API called directly, an AI assistant through the MCP
/// server, or the app itself (workers, seeding). Kept beside <see cref="Channel"/>, which says how the person was known.
/// </summary>
public enum Origin
{
    Screen,
    Api,
    Mcp,
    System,
}

/// <summary>Who may read an audit entry's details (FR-031a, T263): every organiser, or only on expanding it (Keep-apart pairs).</summary>
public enum AuditVisibility
{
    Standard,
    Restricted,
}

/// <summary>
/// The origin of the change being made now, for the request or worker run. Saved with each domain event in the outbox
/// and set again while the event is delivered, so the audit trail records where the change came from.
/// </summary>
public static class OriginContext
{
    private static readonly AsyncLocal<Origin?> CurrentOrigin = new();

    public static Origin? Current
    {
        get => CurrentOrigin.Value;
        set => CurrentOrigin.Value = value;
    }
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
    /// <summary>False when another event saved with the same change is its audit record, so it is not written twice.</summary>
    bool Audited => true;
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

/// <summary>
/// Marks a handler whose effect leaves the app: an email, a push message, a post (#120 FR-008). When a backup is
/// restored, its pending messages stay pending so every other handler still runs, but each handler marked so is
/// recorded as having handled them: the site already told people before the restore, so nobody is told twice.
/// </summary>
public interface IMessagesPeople;
