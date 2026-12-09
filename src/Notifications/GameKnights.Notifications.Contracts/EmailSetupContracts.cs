using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Notifications.Contracts;

/// <summary>The club's mail account as an organiser sees it. The password is never shown: only whether one is stored.</summary>
public sealed record EmailSetupView(bool On, string Host, int Port, string From, string? UserName, bool HasPassword, bool UseSsl);

/// <summary>
/// A change to the club's mail account. Password: null keeps the stored one, empty clears it, anything else
/// replaces it (stored encrypted with Data Protection, never in configuration).
/// </summary>
public sealed record EmailSetupChange(bool On, string Host, int Port, string From, string? UserName, string? Password, bool UseSsl);

/// <summary>What the email channel needs to send, with the password in plain text for the SMTP call only.</summary>
public sealed record SmtpSettings(string Host, int Port, string From, string? UserName, string? Password, bool UseSsl);

/// <summary>Driving port: the organiser sets up the club's mail account in the app.</summary>
public interface IEmailSetup
{
    Task<EmailSetupView> GetAsync(CancellationToken ct);

    Task<Result<EmailSetupView>> SaveAsync(EmailSetupChange change, PersonId organiser, CancellationToken ct);
}

/// <summary>Driving port for the email channel: the account to send through, or null while email is off.</summary>
public interface ISmtpSettings
{
    Task<SmtpSettings?> GetAsync(CancellationToken ct);
}

/// <summary>The club's mail account changed (audited). Never carries the password.</summary>
public sealed record EmailSetupChanged(PersonId? Actor, string Summary) : DomainEvent, IAuditableEvent
{
    public Channel Channel => Channel.SignedIn;
    public string Action => nameof(EmailSetupChanged);
    public string Subject => "email";
    public string? Before => null;
    public string? After => Summary;
}
