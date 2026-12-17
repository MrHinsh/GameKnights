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

        if (pass.Read() is { PersonId: { } remembered } && remembered == person.Value)
        {
            return true;
        }

        var sealedKey = http.HttpContext?.Request.Headers[ForwardedCaller.Header].ToString();
        if (string.IsNullOrEmpty(sealedKey))
        {
            return false;
        }

        try
        {
            return protection.CreateProtector(ForwardedCaller.Purpose).ToTimeLimitedDataProtector().Unprotect(sealedKey) == $"attendee:{person.Value}";
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }
}
