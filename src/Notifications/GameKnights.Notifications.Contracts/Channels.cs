using GameKnights.SharedKernel;

namespace GameKnights.Notifications.Contracts;

/// <summary>One message to one person.</summary>
public sealed record OutgoingNotification(PersonId To, string Address, string Subject, string Body, string? Link);

/// <summary>Slot: delivers a notification (email over SMTP; smtp4dev locally).</summary>
public interface INotificationChannel
{
    Task SendAsync(OutgoingNotification notification, CancellationToken ct);
}

/// <summary>One browser notification to one browser's push subscription.</summary>
public sealed record PushMessage(string Endpoint, string P256dh, string Auth, string Title, string Body, string? Link);

/// <summary>What the browser's push service said: taken, or the subscription is gone and must be forgotten.</summary>
public enum PushOutcome
{
    Sent,
    Gone,
}

/// <summary>Slot: delivers a browser notification (Web Push with the club's VAPID keys), the second channel beside email.</summary>
public interface IBrowserPushSender
{
    /// <summary>The VAPID public key browsers subscribe with (base64url), or null when push isn't set up.</summary>
    string? PublicKey { get; }

    Task<PushOutcome> SendAsync(PushMessage message, CancellationToken ct);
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

    /// <summary>The night, opened for someone who has just got a place on it, where they can withdraw.</summary>
    Task<string> PlaceOnNightLinkAsync(GameNightId night, CancellationToken ct);

    /// <summary>Where a member turns messages off.</summary>
    string Channels();
}
