using System.Net;
using GameKnights.Api.Auth;
using GameKnights.People.SignIn.Auth0;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Signing out with Auth0 (which the development sign-in can't reach): the club cookie is cleared, Auth0's
/// logout is asked to return to the sign-out callback, and the callback lands on Home, never an empty page.
/// </summary>
public class SignOutTests
{
    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Auth0:Domain"] = "tenant.example.test",
            ["Auth0:ClientId"] = "made-up-client",
            ["Auth0:ClientSecret"] = "made-up-secret",
        });
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddAuth0(builder.Configuration)
            .AddCookie(o => o.Cookie.Name = "club");
        // No network: the tenant's discovery document, as Auth0 publishes it.
        builder.Services.Configure<Microsoft.AspNetCore.Authentication.OpenIdConnect.OpenIdConnectOptions>(Auth0SignIn.Scheme, o =>
            o.Configuration = new Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration
            {
                Issuer = "https://tenant.example.test/",
                AuthorizationEndpoint = "https://tenant.example.test/authorize",
                EndSessionEndpoint = "https://tenant.example.test/oidc/logout",
            });
        var app = builder.Build();
        app.UseAuthentication();
        app.MapSignInEndpoints(development: false);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    [Fact]
    public async Task Signing_out_clears_the_cookie_and_ends_on_home()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        var signOut = await client.PostAsync("/auth/sign-out", null, ct);

        Assert.Equal(HttpStatusCode.Redirect, signOut.StatusCode);
        Assert.Contains(signOut.Headers.GetValues("Set-Cookie"), c => c.StartsWith("club=;", StringComparison.Ordinal) && c.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));
        var logout = signOut.Headers.Location!;
        Assert.Equal("tenant.example.test", logout.Host);
        Assert.Equal("/v2/logout", logout.AbsolutePath);
        Assert.Contains("returnTo=" + Uri.EscapeDataString("http://localhost/signout-callback-oidc"), logout.Query, StringComparison.Ordinal);

        // Auth0 returns to the callback with no state: the club's Home, not an empty page.
        var back = await client.GetAsync("/signout-callback-oidc", ct);

        Assert.Equal(HttpStatusCode.Redirect, back.StatusCode);
        Assert.Equal("/", back.Headers.Location!.OriginalString);
    }
}
