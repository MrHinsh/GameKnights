using System.Net.Mail;
using GameKnights.Notifications.Application;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameKnights.Notifications.Channels.Email;

/// <summary>Where email goes. Off unless switched on: locally Aspire switches it on for smtp4dev;
/// a deployment's organiser sets up SMTP in the app.</summary>
public sealed class EmailOptions
{
    public bool Enabled { get; set; }
    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 25;
    public string From { get; set; } = "club@example.test";
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public bool EnableSsl { get; set; }
}

/// <summary>Sends notifications as plain-text email over SMTP; while email is off, logs and sends nothing.</summary>
public sealed class EmailChannel(IOptions<EmailOptions> options, Microsoft.Extensions.Logging.ILogger<EmailChannel> log) : INotificationChannel
{
    public async Task SendAsync(OutgoingNotification notification, CancellationToken ct)
    {
        var o = options.Value;
        if (!o.Enabled)
        {
            if (log.IsEnabled(LogLevel.Information))
            {
                log.LogInformation("Email is off; not sent: {Subject}", notification.Subject);
            }

            return;
        }

        using var client = new SmtpClient(o.SmtpHost, o.SmtpPort) { EnableSsl = o.EnableSsl };
        if (!string.IsNullOrEmpty(o.UserName))
        {
            client.Credentials = new System.Net.NetworkCredential(o.UserName, o.Password);
        }

        using var mail = new MailMessage(o.From, notification.Address, notification.Subject, notification.Body);
        await client.SendMailAsync(mail, ct);
    }
}
