using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A scenario club seeded once with made-up test accounts (example.test emails and a made-up subject):
/// one by sub, linked at seed time, and some by email, linked on a verified sign-in.
/// </summary>
public sealed class TestAccountsClub : IAsyncLifetime
{
    public const string Accounts = """
        {
          "Alex Archer": { "email": "linked.tester@example.test", "role": "member" },
          "Bella Baker": { "email": "unverified.tester@example.test", "role": "organiser" },
          "Callum Carter": { "email": "organiser.tester@example.test", "role": "organiser" },
          "Ethan Ellis": { "sub": "auth0|made-up-subject-0001", "roles": ["organiser", "systemAdmin"] }
        }
        """;

    public string Db { get; } = Path.Combine(Path.GetTempPath(), $"bgc-testaccounts-{Guid.NewGuid():N}.db");

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public static WebApplicationFactory<Program> Start(string db, string accounts) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("Database:Sqlite", $"Data Source={db}")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Seed:Club", "Sheet")
            .UseSetting("Seed:SheetFile", Path.Combine(AppContext.BaseDirectory, "assets", "senario-democracy-01.json"))
            .UseSetting("Seed:TestAccounts", accounts));

    public ValueTask InitializeAsync()
    {
        Factory = Start(Db, Accounts);
        _ = Factory.Services;
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await Factory.DisposeAsync();
}

public class TestAccountLinkTests(TestAccountsClub club) : IClassFixture<TestAccountsClub>
{
    private static async Task<PersonId> ScenarioPersonAsync(IServiceProvider sp, string name, CancellationToken ct)
    {
        var people = sp.GetRequiredService<IPeopleQueries>();
        var all = (await people.GetNameOnlyMembersAsync(ct)).Concat(await people.GetAccountsAsync(ct));
        return all.Single(p => p.DisplayName == name).Id;
    }

    private static async Task<PersonSummary> SignInAsync(IServiceProvider sp, string subject, string email, bool verified, CancellationToken ct)
    {
        var signedIn = await sp.GetRequiredService<ISignIn>().SignInAsync("auth0", subject, SignInEmail.FromProvider(email, verified), "Tester", ct);
        await sp.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(ct);
        return signedIn.Value!;
    }

    [Fact]
    public async Task A_verified_email_links_to_the_scenario_person()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = club.Factory.Services.CreateScope();
        var alex = await ScenarioPersonAsync(scope.ServiceProvider, "Alex Archer", ct);

        var me = await SignInAsync(scope.ServiceProvider, "auth0|made-up-verified", "Linked.Tester@example.test", true, ct);

        Assert.Equal(alex, me.Id);
        Assert.Equal(PersonKindDto.Account, me.Kind);
        // From then on the link follows the subject, whatever the email.
        Assert.Equal(alex, (await SignInAsync(scope.ServiceProvider, "auth0|made-up-verified", "changed@example.test", false, ct)).Id);
    }

    [Fact]
    public async Task An_unverified_email_never_links()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = club.Factory.Services.CreateScope();
        var bella = await ScenarioPersonAsync(scope.ServiceProvider, "Bella Baker", ct);

        var me = await SignInAsync(scope.ServiceProvider, "auth0|made-up-unverified", "unverified.tester@example.test", false, ct);

        Assert.NotEqual(bella, me.Id);
        Assert.Equal(PersonKindDto.NameOnly, (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAsync(bella, ct))!.Kind);
        Assert.NotEqual(RoleDto.Organiser, await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetRoleAsync(me.Id, ct));
    }

    [Fact]
    public async Task The_role_is_applied_on_linking()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = club.Factory.Services.CreateScope();
        var callum = await ScenarioPersonAsync(scope.ServiceProvider, "Callum Carter", ct);
        var membership = scope.ServiceProvider.GetRequiredService<IMembershipQueries>();
        Assert.NotEqual(RoleDto.Organiser, await membership.GetRoleAsync(callum, ct));

        var me = await SignInAsync(scope.ServiceProvider, "auth0|made-up-organiser", "organiser.tester@example.test", true, ct);

        Assert.Equal(callum, me.Id);
        using var after = club.Factory.Services.CreateScope();
        Assert.Equal(RoleDto.Organiser, await after.ServiceProvider.GetRequiredService<IMembershipQueries>().GetRoleAsync(callum, ct));
    }

    [Fact]
    public async Task An_entry_with_a_sub_links_at_seed_time_with_both_roles()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = club.Factory.Services.CreateScope();
        var ethan = await ScenarioPersonAsync(scope.ServiceProvider, "Ethan Ellis", ct);
        var membership = scope.ServiceProvider.GetRequiredService<IMembershipQueries>();

        Assert.Equal(PersonKindDto.Account, (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAsync(ethan, ct))!.Kind);
        Assert.Equal(RoleDto.Organiser, await membership.GetRoleAsync(ethan, ct));
        Assert.True(await membership.IsSystemAdminAsync(ethan, ct));
        Assert.Equal(ethan, (await SignInAsync(scope.ServiceProvider, "auth0|made-up-subject-0001", "any@example.test", false, ct)).Id);
    }

    [Fact]
    public async Task A_seeded_test_account_signed_in_never_gets_the_claim_step()
    {
        // FR-006a: the step is for a new account only; a test account already is its scenario person, history and all.
        var ct = TestContext.Current.CancellationToken;
        PersonId ethan;
        using (var scope = club.Factory.Services.CreateScope())
        {
            ethan = await ScenarioPersonAsync(scope.ServiceProvider, "Ethan Ellis", ct);
        }

        // The development sign-in as that account; its redirect home is not followed (only the cookie is wanted).
        using var client = club.Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var signedIn = await client.PostAsync($"/dev/sign-in/{ethan.Value}", null, ct);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, signedIn.StatusCode);

        var step = await client.GetAsync("/api/me/claim-name", ct);
        step.EnsureSuccessStatusCode();
        Assert.False((await step.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("show").GetBoolean());

        // It counts as answered: a claim is refused, and nothing is merged into the account.
        var claim = await client.PostAsJsonAsync("/api/me/claim-name", new { none = true }, ct);
        Assert.False(claim.IsSuccessStatusCode);
    }

    [Fact]
    public async Task A_person_not_listed_is_not_linked()
    {
        var ct = TestContext.Current.CancellationToken;
        using var scope = club.Factory.Services.CreateScope();
        var daisy = await ScenarioPersonAsync(scope.ServiceProvider, "Daisy Dawson", ct);

        var me = await SignInAsync(scope.ServiceProvider, "auth0|made-up-stranger", "stranger@example.test", true, ct);

        Assert.NotEqual(daisy, me.Id);
        Assert.Equal(PersonKindDto.NameOnly, (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetAsync(daisy, ct))!.Kind);
    }

    [Fact]
    public async Task The_link_survives_a_re_seed()
    {
        var ct = TestContext.Current.CancellationToken;
        PersonId ethan;
        using (var scope = club.Factory.Services.CreateScope())
        {
            ethan = await ScenarioPersonAsync(scope.ServiceProvider, "Ethan Ellis", ct);
        }

        // The app starts again on the same database with the same test accounts: the seed runs again.
        await using var again = TestAccountsClub.Start(club.Db, TestAccountsClub.Accounts);
        using var scope2 = again.Services.CreateScope();
        var me = await SignInAsync(scope2.ServiceProvider, "auth0|made-up-subject-0001", "any@example.test", false, ct);
        Assert.Equal(ethan, me.Id);
        Assert.Equal(RoleDto.Organiser, await scope2.ServiceProvider.GetRequiredService<IMembershipQueries>().GetRoleAsync(ethan, ct));
    }

    [Fact]
    public async Task A_key_that_is_no_scenario_person_stops_the_seed_naming_the_key_only()
    {
        var db = Path.Combine(Path.GetTempPath(), $"bgc-testaccounts-{Guid.NewGuid():N}.db");
        await using var factory = TestAccountsClub.Start(db, """{ "Nobody Here": { "email": "hidden.value@example.test", "role": "organiser" } }""");
        var error = Assert.ThrowsAny<Exception>(() => factory.Services);
        var message = error.ToString();
        Assert.Contains("Nobody Here", message, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden.value", message, StringComparison.Ordinal);
    }
}
