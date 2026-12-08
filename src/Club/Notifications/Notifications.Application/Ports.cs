using BoardGameClub.Notifications.Domain;
using BoardGameClub.SharedKernel;

namespace BoardGameClub.Notifications.Application;

/// <summary>One message to one person.</summary>
public sealed record OutgoingNotification(PersonId To, string Address, string Subject, string Body, string? Link);

/// <summary>Driven port: delivers a notification (email over SMTP; smtp4dev locally).</summary>
public interface INotificationChannel
{
    Task SendAsync(OutgoingNotification notification, CancellationToken ct);
}

/// <summary>Driven port: the absolute links a message carries (the App knows the site address and signs links).</summary>
public interface IMessageLinks
{
    /// <summary>Where members nominate games.</summary>
    string HostCall();

    /// <summary>The night's current open link; a signed-in member votes there as themselves.</summary>
    Task<string> OpenLinkAsync(GameNightId night, CancellationToken ct);

    /// <summary>The night's read-only tables link.</summary>
    Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct);

    /// <summary>Where a member turns messages off.</summary>
    string Channels();
}

/// <summary>Driven port: Notifications' persistence.</summary>
public interface INotificationsRepository
{
    Task<ChannelPreference?> GetPreferenceAsync(PersonId person, CancellationToken ct);
    Task<IReadOnlyList<ChannelPreference>> GetPreferencesAsync(IReadOnlyCollection<PersonId> people, CancellationToken ct);
    void Add(ChannelPreference preference);
    Task<bool> WasSentAsync(Guid eventId, PersonId person, CancellationToken ct);
    void Add(Message message);
    Task<IReadOnlyList<Message>> GetPendingAsync(int max, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}
