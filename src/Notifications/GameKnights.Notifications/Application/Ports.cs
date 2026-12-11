using GameKnights.Notifications.Domain;
using GameKnights.SharedKernel;

namespace GameKnights.Notifications.Application;


/// <summary>Driven port: Notifications' persistence.</summary>
public interface INotificationsRepository
{
    Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct);
    Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct);
    void Add(ChannelPreference preference);
    Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct);
    void Add(Message message);
    Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct);
    /// <summary>Events saved with the next SaveAsync.</summary>
    GameKnights.SharedKernel.Events.IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Driven port: people's browser push subscriptions (board 19).</summary>
public interface IPushSubscriptions
{
    Task<IReadOnlyList<PushSubscription>> GetForAsync(PersonId person, CancellationToken ct);
    Task<PushSubscription?> GetAsync(Guid id, CancellationToken ct);
    Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken ct);
    /// <summary>Whether this event's browser notification was already queued to this subscription.</summary>
    Task<bool> WasPushedAsync(Guid eventId, PersonId person, Guid subscription, CancellationToken ct);
    void Add(PushSubscription subscription);
    void Remove(PushSubscription subscription);
    Task SaveAsync(CancellationToken ct);
}
