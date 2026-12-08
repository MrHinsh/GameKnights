using System.Net.Mail;
using BoardGameClub.Notifications.Application;
using Microsoft.Extensions.Options;

namespace BoardGameClub.Infrastructure.Email;

/// <summary>Where email goes: smtp4dev locally, an SMTP relay in Azure.</summary>
public sealed class EmailOptions
{
    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 25;
    public string From { get; set; } = "club@example.test";
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public bool EnableSsl { get; set; }
}

/// <summary>Sends notifications as plain-text email over SMTP.</summary>
public sealed class EmailChannel(IOptions<EmailOptions> options) : INotificationChannel
{
    public async Task SendAsync(OutgoingNotification notification, CancellationToken ct)
    {
        var o = options.Value;
        using var client = new SmtpClient(o.SmtpHost, o.SmtpPort) { EnableSsl = o.EnableSsl };
        if (!string.IsNullOrEmpty(o.UserName))
        {
            client.Credentials = new System.Net.NetworkCredential(o.UserName, o.Password);
        }

        using var mail = new MailMessage(o.From, notification.Address, notification.Subject, notification.Body);
        await client.SendMailAsync(mail, ct);
    }
}
