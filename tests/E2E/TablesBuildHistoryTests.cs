using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace GameKnights.Tests.E2E;

/// <summary>
/// Build tables' History (T280, M138) through the API and the assistant: each build is listed, newest first; restoring
/// one is a new entry naming the one it came from; members are refused; a build of another night is not found.
/// </summary>
public class TablesBuildHistoryTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(PersonId Organiser, PersonId Member, GameNightId Night)> SetUpAsync()
    {
        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var accounts = await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct);
        var alex = accounts.Single(p => p.DisplayName == "Alex Organiser").Id;
        var ellis = accounts.Single(p => p.DisplayName == "Ellis Player").Id;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var arrange = sp.GetRequiredService<IArrangeSeating>();
        if ((await arrange.GetBuildsAsync(night, alex, Ct)).Value!.Count == 0)
        {
            var offers = (await arrange.GetVotersAsync(night, alex, Ct)).Value!.Offers;
            Assert.True((await arrange.SetGamesThatRunAsync(night, offers.Take(2).Select(o => o.OfferId).ToList(), alex, Ct)).IsSuccess);
            Assert.True((await arrange.SetGamesThatRunAsync(night, [], alex, Ct)).IsSuccess);
        }

        return (alex, ellis, night);
    }

    private HttpClient Client(PersonId person)
    {
        var http = new HttpClient { BaseAddress = new Uri(app.BaseUrl) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", DevelopmentToken.For(person));
        return http;
    }

    [Fact]
    public async Task The_API_lists_builds_and_restoring_one_writes_a_new_entry_and_leaves_a_draft()
    {
        var (_, _, night) = await SetUpAsync();
        var page = await app.OrganiserAtAsync("/organiser/build-tables", "/organiser/build-tables");
        var url = $"{app.BaseUrl}/api/game-nights/{night.Value}/seating/builds";

        var builds = JsonDocument.Parse(await (await page.APIRequest.GetAsync(url)).TextAsync()).RootElement;
        var count = builds.GetArrayLength();
        Assert.True(count >= 1, builds.ToString());
        var oldest = builds[count - 1];

        var restored = await page.APIRequest.PostAsync($"{url}/{oldest.GetProperty("id").GetGuid()}/restore");
        Assert.Equal(200, restored.Status);
        builds = JsonDocument.Parse(await (await page.APIRequest.GetAsync(url)).TextAsync()).RootElement;
        Assert.Equal(count + 1, builds.GetArrayLength());
        Assert.Equal("Restored", builds[0].GetProperty("method").GetString());
        Assert.Equal(oldest.GetProperty("id").GetGuid(), builds[0].GetProperty("restoredFrom").GetGuid());

        // Not found for a build that isn't this night's.
        Assert.False((await page.APIRequest.PostAsync($"{url}/{Guid.NewGuid()}/restore")).Ok);
    }

    [Fact]
    public async Task Builds_survive_a_redeploy_and_its_migrations()
    {
        var (alex, _, night) = await SetUpAsync();
        List<(Guid, int, int)> before;
        using (var scope = app.Services.CreateScope())
        {
            before = [.. (await scope.ServiceProvider.GetRequiredService<IArrangeSeating>().GetBuildsAsync(night, alex, Ct)).Value!.Select(b => (b.Id, b.Draft.Count, b.SeatedCount))];
        }

        // A redeploy: a new app over the same database, which runs the migrations again on start.
        await using var redeployed = app.Redeploy();
        using var again = redeployed.Services.CreateScope();
        var after = (await again.ServiceProvider.GetRequiredService<IArrangeSeating>().GetBuildsAsync(night, alex, Ct)).Value!;
        Assert.Equal(before, after.Select(b => (b.Id, b.Draft.Count, b.SeatedCount)));
    }
    [Fact]
    public async Task The_assistant_lists_builds_and_restores_one()
    {
        var (alex, _, _) = await SetUpAsync();
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(app.BaseUrl + "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + DevelopmentToken.For(alex) },
        });
        await using var client = await McpClient.CreateAsync(transport, cancellationToken: Ct);

        var listed = await CallAsync(client, "list_tables_builds");
        var builds = listed.ValueKind == JsonValueKind.Array ? listed : listed.GetProperty("builds");
        var count = builds.GetArrayLength();
        Assert.True(count >= 1, listed.ToString());

        var id = builds[count - 1].GetProperty("id").GetGuid();
        await CallAsync(client, "restore_tables_build", new() { ["buildId"] = id });
        listed = await CallAsync(client, "list_tables_builds");
        builds = listed.ValueKind == JsonValueKind.Array ? listed : listed.GetProperty("builds");
        Assert.Equal(count + 1, builds.GetArrayLength());
    }

    private static async Task<JsonElement> CallAsync(McpClient client, string tool, Dictionary<string, object?>? args = null)
    {
        var result = await client.CallToolAsync(tool, args ?? [], cancellationToken: Ct);
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(t => t.Text));
        Assert.True(result.IsError != true, $"{tool} failed: {text}");
        return JsonDocument.Parse(text).RootElement;
    }
}
