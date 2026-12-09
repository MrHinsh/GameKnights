using GameKnights.Api.Client;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace GameKnights.Mcp;

/// <summary>
/// Forwards the MCP caller's account to the API, the way the screens forward the signed-in member: the
/// access token was already turned into the club's claims for this request, and those claims are sealed
/// into a short-lived club cookie (the cookie handler's own Data Protection keys) on the server-to-server
/// call only. No account on the request: nothing is added, and the API refuses what needs one.
/// </summary>
public sealed class ForwardAccessToken(IHttpContextAccessor http, IOptionsMonitor<CookieAuthenticationOptions> cookies, TimeProvider clock) : IApiIdentity
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public Task ApplyAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var user = http.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true || user.FindFirst(McpSetup.AccountClaim) is null)
        {
            return Task.CompletedTask;
        }

        var options = cookies.Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var now = clock.GetUtcNow();
        var ticket = new AuthenticationTicket(
            user,
            new AuthenticationProperties { IssuedUtc = now, ExpiresUtc = now + Lifetime, AllowRefresh = false },
            CookieAuthenticationDefaults.AuthenticationScheme);
        request.Headers.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return Task.CompletedTask;
    }
}
