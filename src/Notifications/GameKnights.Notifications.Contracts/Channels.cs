using GameKnights.SharedKernel;

namespace GameKnights.Notifications.Contracts;

/// <summary>One message to one person.</summary>
public sealed record OutgoingNotification(PersonId To, string Address, string Subject, string Body, string? Link);

/// <summary>Slot: delivers a notification (email over SMTP; smtp4dev locally).</summary>
public interface INotificationChannel
{
    Task SendAsync(OutgoingNotification notification, CancellationToken ct);
}

/// <summary>Driven port: the absolute links a message carries (the host knows the site address and signs links).</summary>
public interface IMessageLinks
{
    /// <summary>Where members nominate games.</summary>
    string HostCall();

    /// <summary>The club link, opened on the night; a signed-in member votes there as themselves.</summary>
    Task<string> ClubLinkAsync(GameNightId night, CancellationToken ct);

    /// <summary>The club link, opened on the night's published tables.</summary>
    Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct);

    /// <summary>Where a member turns messages off.</summary>
    string Channels();
}
