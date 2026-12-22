using GameKnights.GameNights.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;

namespace GameKnights.Web.Api;

/// <summary>
/// Seals which browser a screen's API call is for (FR-101-4, <see cref="ForwardedCaller"/>), so the API's limits count
/// each browser on its own rather than the web host as one caller. The browser is the name its attendee cookie
/// remembers, else the cookie's own browser id, else its address. The circuit's connection request carries the
/// browser's cookie and address.
/// </summary>
public static class ForwardBrowser
{
    public static string? KeyFor(HttpContext? context, IAttendeePassReader? pass) =>
        pass?.Read() switch
        {
            { PersonId: { } person, Link: var link } => ForwardedCaller.AttendeeKey(person, link),
            { Browser: { } browser } => $"browser:{browser}",
            _ => context?.Connection.RemoteIpAddress is { } ip ? $"ip:{ip}" : null,
        };

    public static string Seal(IDataProtectionProvider protection, string key) =>
        protection.CreateProtector(ForwardedCaller.Purpose).ToTimeLimitedDataProtector().Protect(key, ForwardedCaller.Lifetime);
}
