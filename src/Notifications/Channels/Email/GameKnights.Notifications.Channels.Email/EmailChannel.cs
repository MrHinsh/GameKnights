using System.Net.Mail;
using GameKnights.Notifications.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameKnights.Notifications.Channels.Email;

/// <summary>
/// Email from configuration, for development only: Aspire switches it on for smtp4dev, and the host
/// turns it off outside Development. A deployment's email comes only from the club's own mail account,
/// set up by an organiser in the app (Notifications' EmailSetup), which also wins in development.
/// </summary>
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

/// <summary>
/// Sends notifications as plain-text email over SMTP: through the account an organiser set up in the app,
/// or else (in development only) the configuration; while neither is on, logs and sends nothing.
/// </summary>
public sealed class EmailChannel(IOptions<EmailOptions> options, IServiceScopeFactory scopes, ILogger<EmailChannel> log) : INotificationChannel
{
    public async Task SendAsync(OutgoingNotification notification, CancellationToken ct)
    {
        var smtp = await SettingsAsync(ct);
        if (smtp is null)
        {
            if (log.IsEnabled(LogLevel.Information))
            {
                log.LogInformation("Email is off; not sent: {Subject}", notification.Subject);
            }

            return;
        }

        using var client = new SmtpClient(smtp.Host, smtp.Port) { EnableSsl = smtp.UseSsl };
        if (!string.IsNullOrEmpty(smtp.UserName))
        {
            client.Credentials = new System.Net.NetworkCredential(smtp.UserName, smtp.Password);
        }

        using var mail = new MailMessage(smtp.From, notification.Address, notification.Subject, notification.Body);
        await client.SendMailAsync(mail, ct);
    }

    private async Task<SmtpSettings?> SettingsAsync(CancellationToken ct)
    {
        using (var scope = scopes.CreateScope())
        {
            if (scope.ServiceProvider.GetService<ISmtpSettings>() is { } inApp && await inApp.GetAsync(ct) is { } set)
            {
                return set;
            }
        }

        var o = options.Value;
        return o.Enabled ? new SmtpSettings(o.SmtpHost, o.SmtpPort, o.From, o.UserName, o.Password, o.EnableSsl) : null;
    }
}
