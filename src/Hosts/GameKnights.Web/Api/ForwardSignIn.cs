using GameKnights.Api.Client;
using GameKnights.GameNights.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Options;

namespace GameKnights.Web.Api;

/// <summary>
/// Forwards the signed-in member to the API. A Blazor Server circuit has no browser request to copy
/// the cookie from, so this seals the circuit's own user into a short-lived club cookie, with the same
/// Data Protection keys the cookie handler uses, and sends it on the server-to-server call only.
/// Nobody signed in: nothing is added and the API sees an anonymous caller (the open link).
/// </summary>
public sealed class ForwardSignIn(
    AuthenticationStateProvider auth,
    IOptionsMonitor<CookieAuthenticationOptions> cookies,
    TimeProvider clock,
    IDataProtectionProvider protection,
    IHttpContextAccessor http,
    IAttendeePassReader? pass = null,
    AttendeeSession? session = null) : IApiIdentity
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public async Task ApplyAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // Which browser this is, for the API's limits (FR-101-4) and for whose picks it may change (FR-305-9): the name
        // given in this session first, as the cookie the session started with may not have it yet. Sealed, so only this app can say it.
        if ((session is { PersonId: { } given, Link: { } link } ? ForwardedCaller.AttendeeKey(given, link) : ForwardBrowser.KeyFor(http.HttpContext, pass)) is { } browser)
        {
            request.Headers.Add(ForwardedCaller.Header, ForwardBrowser.Seal(protection, browser));
        }

        var user = (await auth.GetAuthenticationStateAsync()).User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var options = cookies.Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var now = clock.GetUtcNow();
        var ticket = new AuthenticationTicket(
            user,
            new AuthenticationProperties { IssuedUtc = now, ExpiresUtc = now + Lifetime, AllowRefresh = false },
            CookieAuthenticationDefaults.AuthenticationScheme);
        request.Headers.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
    }
}
