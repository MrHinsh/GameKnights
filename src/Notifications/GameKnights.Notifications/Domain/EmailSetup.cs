using GameKnights.SharedKernel;

namespace GameKnights.Notifications.Domain;

/// <summary>
/// The club's own mail account, set up by an organiser in the app (docs/archive/design.md, Email: SMTP with the
/// hosting club's own account, off until it is set up). One per club. The password is kept only in its
/// protected (encrypted) form; this class never sees it in plain text.
/// </summary>
public sealed class EmailSetup
{
    public const int TheKey = 1;

    private EmailSetup() { }

    public int Key { get; private set; } = TheKey;
    public bool On { get; private set; }
    public string Host { get; private set; } = "";
    public int Port { get; private set; } = 587;
    public string From { get; private set; } = "";
    public string? UserName { get; private set; }
    public string? ProtectedPassword { get; private set; }
    public bool UseSsl { get; private set; } = true;
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Email is off until an organiser sets it up.</summary>
    public static EmailSetup Off() => new();

    /// <summary>
    /// Change the account. A null protected password keeps the one stored; an empty one clears it.
    /// Switching on needs a server and a from address.
    /// </summary>
    public Refusal? Change(bool on, string host, int port, string from, string? userName, string? protectedPassword, bool useSsl, DateTimeOffset now)
    {
        host = (host ?? "").Trim();
        from = (from ?? "").Trim();
        if (port is < 1 or > 65535)
        {
            return Refuse.Invalid("email-port", "The port is a number from 1 to 65535; your mail provider gives it, often 587.");
        }

        if (from.Length > 0 && (!from.Contains('@', StringComparison.Ordinal) || from.Length > 320))
        {
            return Refuse.Invalid("email-from", "The from address must be an email address, for example club@example.org.");
        }

        if (on && (host.Length == 0 || from.Length == 0))
        {
            return Refuse.Invalid("email-incomplete", "To switch email on, give the mail server and the from address.");
        }

        if (host.Length > 253)
        {
            return Refuse.Invalid("email-host", "That mail server name is too long.");
        }

        On = on;
        Host = host;
        Port = port;
        From = from;
        UserName = string.IsNullOrWhiteSpace(userName) ? null : userName.Trim();
        if (protectedPassword is not null)
        {
            ProtectedPassword = protectedPassword.Length == 0 ? null : protectedPassword;
        }

        UseSsl = useSsl;
        UpdatedAt = now;
        return null;
    }
}
