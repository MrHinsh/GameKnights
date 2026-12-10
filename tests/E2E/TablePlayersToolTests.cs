using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;

namespace GameKnights.Tests.E2E;

/// <summary>
/// set_table_players (M101, named 2026-12-10, NM-17): an organiser's assistant changes a draft table's
/// fewest and most players; its host stays; a most below the people already seated is refused. Runs on a
/// club of its own (<see cref="ImportApp"/>), through the MCP tool and so the API.
/// </summary>
public class TablePlayersToolTests(ImportApp app) : IClassFixture<ImportApp>
{
    [Fact]
    public async Task An_organiser_changes_a_tables_players_and_its_host_stays()
    {
        var ct = TestContext.Current.CancellationToken;
        TableDto table;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(ct))!.Id;
            var alex = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
            var built = await sp.GetRequiredService<IArrangeSeating>().BuildAsync(night, "Borda", null, alex, ct);
            Assert.True(built.IsSuccess, built.Refusal?.Message);
            table = built.Value!.Draft[0];
        }

        await using var client = await app.ConnectAsync("Alex Organiser");
        var max = Math.Max(table.Seats.Count + 2, 3);
        var result = await client.CallToolAsync("set_table_players", new Dictionary<string, object?>
        {
            ["tableNo"] = table.TableNo,
            ["minPlayers"] = 2,
            ["maxPlayers"] = max,
        }, cancellationToken: ct);
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(t => t.Text));
        Assert.True(result.IsError != true, text);
        var changed = JsonDocument.Parse(text).RootElement.GetProperty("tables").EnumerateArray()
            .Single(t => t.GetProperty("tableNo").GetInt32() == table.TableNo);
        Assert.Equal(max, changed.GetProperty("maxPlayers").GetInt32());
        Assert.Equal(2, changed.GetProperty("minPlayers").GetInt32());
        Assert.Equal(table.Host.Value, changed.GetProperty("host").GetProperty("id").GetGuid());

        if (table.Seats.Count > 1)
        {
            var refused = await client.CallToolAsync("set_table_players", new Dictionary<string, object?>
            {
                ["tableNo"] = table.TableNo,
                ["minPlayers"] = 1,
                ["maxPlayers"] = table.Seats.Count - 1,
            }, cancellationToken: ct);
            Assert.True(refused.IsError);
        }
    }
}
