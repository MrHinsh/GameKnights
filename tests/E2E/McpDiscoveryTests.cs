using System.Net;
using System.Text.Json;
using GameKnights.Membership.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// An assistant (ChatGPT, or any other) starts by reading the MCP server's protected resource metadata, unsigned.
/// If that document fails, no assistant can sign in at all, so it must always answer, with the club's own name.
/// </summary>
public class McpDiscoveryTests(RunningApp app) : IClassFixture<RunningApp>
{
    [Theory]
    [InlineData("/.well-known/oauth-protected-resource/mcp")]
    [InlineData("/.well-known/oauth-protected-resource")]
    public async Task The_discovery_document_answers_without_signing_in_and_names_the_club(string path)
    {
        var ct = TestContext.Current.CancellationToken;
        string clubName;
        using (var scope = app.Services.CreateScope())
        {
            clubName = (await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetClubSettingsAsync(ct)).Name;
        }

        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        var response = await http.GetAsync(path, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        Assert.EndsWith("/mcp", doc.RootElement.GetProperty("resource").GetString());
        Assert.Equal(clubName, doc.RootElement.GetProperty("resource_name").GetString());
    }

    [Fact]
    public async Task A_call_without_a_token_is_challenged_with_where_to_sign_in()
    {
        var ct = TestContext.Current.CancellationToken;
        using var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}""", System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json, text/event-stream");
        var response = await http.SendAsync(request, ct);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("oauth-protected-resource", string.Join(" ", response.Headers.WwwAuthenticate.Select(h => h.ToString())));
    }
}
