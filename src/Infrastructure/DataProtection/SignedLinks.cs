using System.Globalization;
using BoardGameClub.GameNights.Application;
using BoardGameClub.SharedKernel;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

namespace BoardGameClub.Infrastructure.DataProtection;

/// <summary>
/// Signed open-link tokens. The token names the game night and the link version, so an organiser
/// replacing the link (bumping the version) makes older tokens stop working.
/// </summary>
public sealed class GameNightLinks(IDataProtectionProvider provider) : IGameNightLinks
{
    private readonly IDataProtector _protector = provider.CreateProtector("BoardGameClub.OpenLink.v1");

    public string Create(GameNightId night, int version) =>
        WebEncoders.Base64UrlEncode(_protector.Protect(System.Text.Encoding.UTF8.GetBytes($"{night.Value:N}:{version}")));

    public (GameNightId Night, int Version)? Read(string token)
    {
        try
        {
            var text = System.Text.Encoding.UTF8.GetString(_protector.Unprotect(WebEncoders.Base64UrlDecode(token)));
            var parts = text.Split(':');
            return parts.Length == 2 && Guid.TryParseExact(parts[0], "N", out var id) && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var v)
                ? (new GameNightId(id), v)
                : null;
        }
        catch (Exception e) when (e is FormatException or System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}

/// <summary>Signed, expiring read-only tables links (Seating's ITableLinks is wired by the App).</summary>
public sealed class TableLinkTokens(IDataProtectionProvider provider) : BoardGameClub.Seating.Application.ITableLinks
{
    private readonly ITimeLimitedDataProtector _protector = provider.CreateProtector("BoardGameClub.TablesLink.v1").ToTimeLimitedDataProtector();

    public string Create(GameNightId night, DateTimeOffset expires) =>
        WebEncoders.Base64UrlEncode(_protector.Protect(night.Value.ToByteArray(), expires));

    public GameNightId? Read(string token)
    {
        try
        {
            return new GameNightId(new Guid(_protector.Unprotect(WebEncoders.Base64UrlDecode(token), out _)));
        }
        catch (Exception e) when (e is FormatException or System.Security.Cryptography.CryptographicException or ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>The club's invite link: a signed, non-expiring token (one club per deployment).</summary>
public sealed class InviteLinkTokens(IDataProtectionProvider provider) : BoardGameClub.Membership.Application.Joining.IInviteLinks
{
    private const string Payload = "club-invite";
    private readonly IDataProtector _protector = provider.CreateProtector("BoardGameClub.InviteLink.v1");

    public string Create() => WebEncoders.Base64UrlEncode(_protector.Protect(System.Text.Encoding.UTF8.GetBytes(Payload)));

    public bool IsValid(string token)
    {
        try
        {
            return System.Text.Encoding.UTF8.GetString(_protector.Unprotect(WebEncoders.Base64UrlDecode(token))) == Payload;
        }
        catch (Exception e) when (e is FormatException or System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }
}

/// <summary>One-time setup link printed by the first deploy.</summary>
public sealed class SetupLinkTokens(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("BoardGameClub.SetupLink.v1");

    public string Create(Guid secret) => WebEncoders.Base64UrlEncode(_protector.Protect(secret.ToByteArray()));

    public Guid? Read(string token)
    {
        try
        {
            return new Guid(_protector.Unprotect(WebEncoders.Base64UrlDecode(token)));
        }
        catch (Exception e) when (e is FormatException or System.Security.Cryptography.CryptographicException or ArgumentException)
        {
            return null;
        }
    }
}
