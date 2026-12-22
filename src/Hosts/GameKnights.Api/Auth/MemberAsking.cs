using GameKnights.GameNights.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.DataProtection;

namespace GameKnights.Api.Auth;

/// <summary>
/// Whether the caller is the member a read is about (FR-101-12: remembered marks are never shown to others): the
/// signed-in account itself; or, for a name-only member, the name this browser's attendee cookie remembers, whether the
/// browser called directly or a screen's call was sealed for it by the web host (<see cref="ForwardedCaller"/>).
/// </summary>
public sealed class MemberAsking(IHttpContextAccessor http, IAttendeePassReader pass, IDataProtectionProvider protection, CurrentMember current)
{
    public async Task<bool> IsAsync(PersonId person)
    {
        if (await current.GetPersonIdAsync() is { } me)
        {
            return me == person;
        }

        return (pass.Read() is { PersonId: { } remembered } && remembered == person.Value) || Forwarded()?.PersonId == person.Value;
    }

    /// <summary>
    /// The name-only member the calling browser remembers and the club link it came through: from its own cookie, else from
    /// the key the web host sealed for it. An unsealed or altered key names nobody.
    /// </summary>
    public (Guid PersonId, string Link)? Remembered() =>
        pass.Read() is { PersonId: { } remembered } p ? (remembered, p.Link) : Forwarded();

    private (Guid PersonId, string Link)? Forwarded()
    {
        var sealedKey = http.HttpContext?.Request.Headers[ForwardedCaller.Header].ToString();
        if (string.IsNullOrEmpty(sealedKey))
        {
            return null;
        }

        try
        {
            return ForwardedCaller.ReadAttendee(protection.CreateProtector(ForwardedCaller.Purpose).ToTimeLimitedDataProtector().Unprotect(sealedKey));
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }
}