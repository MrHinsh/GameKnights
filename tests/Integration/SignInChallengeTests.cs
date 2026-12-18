using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #56, FR-001: a signed-out visitor to an organiser page is sent straight to the hosted sign-in with the page as
/// its return address (Martin's decision of 2026-12-15; "Sign in first" is retired). The host runs outside
/// Development, so the cookie's sign-in path is the hosted one, <c>/auth/sign-in</c>; no Auth0 tenant is set, so
/// nothing calls out. Auth0's own pages and its callback are not covered here.
/// </summary>
[Trait("Category", "Integration")]
public sealed class SignInChallengeTests : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-signin-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Testing")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .UseSetting("Backups:Folder", _db + ".backups")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", "Warning"));
        return ValueTask.CompletedTask;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task A_signed_out_visitor_to_an_organiser_page_is_sent_to_the_hosted_sign_in_and_back()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri("/organiser/members", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        var target = location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
        Assert.Equal("/auth/sign-in?ReturnUrl=%2Forganiser%2Fmembers", target);
    }

    /// <summary>#56, FR-002: the unreachable signed-out "Sign in first" branch stays out of the routes.</summary>
    [Fact]
    [Trait("Category", "Integration")]
    public void The_routes_have_no_sign_in_first_page()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Hosts", "GameKnights.Web", "Routes.razor"))) { dir = dir.Parent; }
        Assert.NotNull(dir);
        var routes = File.ReadAllText(Path.Combine(dir.FullName, "src", "Hosts", "GameKnights.Web", "Routes.razor"));
        Assert.DoesNotContain("Sign in first", routes, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Not for you", routes, StringComparison.Ordinal);
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _db, _db + "-wal", _db + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }

        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }
    }
}
