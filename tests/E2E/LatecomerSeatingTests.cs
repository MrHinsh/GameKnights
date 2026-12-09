using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A latecomer: the organiser seats someone who hasn't signed up, and they are signed up in the same step
/// (by proxy, so it is audited). Runs on a club of its own (<see cref="ImportApp"/>), through the MCP tool
/// and so the API.
/// </summary>
public class LatecomerSeatingTests(ImportApp app) : IClassFixture<ImportApp>
{
    [Fact]
    public async Task Seating_someone_who_has_not_signed_up_signs_them_up()
    {
        var ct = TestContext.Current.CancellationToken;
        PersonId latecomer;
        int table;
        GameNightId night;
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(ct))!.Id;
            var people = sp.GetRequiredService<IPeopleQueries>();
            var alex = (await people.GetAccountsAsync(ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
            var registered = (await sp.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, ct)).Select(r => r.PersonId).ToHashSet();
            latecomer = (await people.GetNameOnlyMembersAsync(ct)).First(p => !registered.Contains(p.Id)).Id;
            var built = await sp.GetRequiredService<IArrangeSeating>().BuildAsync(night, "Borda", null, alex, ct);
            Assert.True(built.IsSuccess, built.Refusal?.Message);
            table = built.Value!.Draft[0].TableNo;
        }

        await using var client = await app.ConnectAsync("Alex Organiser");
        var result = await client.CallToolAsync("seat_person", new Dictionary<string, object?>
        {
            ["personId"] = latecomer.Value,
            ["tableNo"] = table,
        }, cancellationToken: ct);
        var text = string.Concat(result.Content.OfType<TextContentBlock>().Select(t => t.Text));
        Assert.True(result.IsError != true, text);
        Assert.Contains(latecomer.Value.ToString(), JsonDocument.Parse(text).RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);

        using var after = app.Services.CreateScope();
        var registrations = await after.ServiceProvider.GetRequiredService<IGameNightQueries>().GetRegistrationsAsync(night, ct);
        Assert.Contains(registrations, r => r.PersonId == latecomer);
    }
}