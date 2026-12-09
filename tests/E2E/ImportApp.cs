using System.Net.Http.Headers;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A club of its own for the club import: the sample club (an organiser account, members with accounts
/// and name-only members) on a throwaway SQLite file, so what an import adds touches no other journey.
/// </summary>
public sealed class ImportApp : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-import-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    /// <summary>The import file the tests use: a few people, games, two past nights and this week.</summary>
    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "assets", "import-small.json");

    public string BaseUrl { get; private set; } = "";
    public IServiceProvider Services => _factory.Services;

    public ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .UseUrls("http://127.0.0.1:0"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        return ValueTask.CompletedTask;
    }

    /// <summary>An MCP client signed in as an account holder through a development access token (the API takes the MCP server's forwarded sign-in).</summary>
    public async Task<McpClient> ConnectAsync(string name)
    {
        using var scope = Services.CreateScope();
        var account = (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAccountsAsync(default)).First(a => a.DisplayName == name);
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(BaseUrl + "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + DevelopmentToken.For(account.Id) },
        });
        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }
    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }
}
