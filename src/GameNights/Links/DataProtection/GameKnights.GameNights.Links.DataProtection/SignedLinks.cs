using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

namespace GameKnights.GameNights.Links.DataProtection;

/// <summary>
/// The club link's token: signed, non-expiring, naming the link's version (one club per deployment),
/// so an organiser resetting the link (bumping the version) makes older tokens stop working. Version 1
/// keeps the invite link's payload, so a link already shared stays valid until the first reset.
/// </summary>
public sealed class ClubLinkTokens(IDataProtectionProvider provider) : GameKnights.Membership.Contracts.IClubLinks
{
    private const string Payload = "club-invite";
    private readonly IDataProtector _protector = provider.CreateProtector("BoardGameClub.InviteLink.v1");

    public string Create(int version) =>
        WebEncoders.Base64UrlEncode(_protector.Protect(System.Text.Encoding.UTF8.GetBytes(
            version == 1 ? Payload : $"{Payload}:{version.ToString(CultureInfo.InvariantCulture)}")));

    public int? Read(string token)
    {
        try
        {
            var text = System.Text.Encoding.UTF8.GetString(_protector.Unprotect(WebEncoders.Base64UrlDecode(token)));
            if (text == Payload)
            {
                return 1;
            }

            return text.StartsWith(Payload + ":", StringComparison.Ordinal)
                && int.TryParse(text.AsSpan(Payload.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var v)
                ? v
                : null;
        }
        catch (Exception e) when (e is FormatException or System.Security.Cryptography.CryptographicException)
        {
            return null;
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
