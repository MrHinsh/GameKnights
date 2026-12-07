using BoardGameClub.SharedKernel;

namespace BoardGameClub.Notifications.Application;

/// <summary>One message to one person.</summary>
public sealed record OutgoingNotification(PersonId To, string Address, string Subject, string Body, string? Link);

/// <summary>Driven port: delivers a notification (email via Azure Communication Services, smtp4dev locally).</summary>
public interface INotificationChannel
{
    Task SendAsync(OutgoingNotification notification, CancellationToken ct);
}
