using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The sheet seed (Seed:Club = Sheet, as the AppHost runs it) makes the club's people name-only members,
/// as they are before they sign up; only the organiser has an account.
/// </summary>
public class SheetSeedTests
{
    [Fact]
    public async Task Everyone_from_the_sheet_but_the_organiser_is_a_name_only_member()
    {
        var ct = TestContext.Current.CancellationToken;
        var db = Path.Combine(Path.GetTempPath(), $"bgc-sheet-{Guid.NewGuid():N}.db");
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json")));

        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var organisers = await sp.GetRequiredService<IMembershipQueries>().GetOrganisersAsync(ct);
        var people = sp.GetRequiredService<IPeopleQueries>();
        Assert.True((await people.GetNameOnlyMembersAsync(ct)).Count > 10);
        var accounts = (await people.GetAccountsAsync(ct)).Select(p => p.Id).ToList();
        Assert.Equal(organisers.OrderBy(p => p.Value), accounts.OrderBy(p => p.Value));
    }
}