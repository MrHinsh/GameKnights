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
