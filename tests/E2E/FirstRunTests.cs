using System.Text.RegularExpressions;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.People.SignIn.Development;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// A fresh deployment (FR-035, T088): no club, no organiser, the setup token from configuration (Key Vault on
/// Azure) and the club's name from configuration. Two people with accounts and no role.
/// </summary>
public sealed class FirstRunApp : IAsyncLifetime, ISharedBrowser
{
    public const string Token = "first-run-token-for-tests";
    /// <summary>A club name in configuration, which setting up ignores: the name is entered in the app (FR-036).</summary>
    public const string ClubName = "First Run Club";

    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-e2e-firstrun-{Guid.NewGuid():N}.db");
    private WebApplicationFactory<Program> _factory = null!;

    public string BaseUrl { get; private set; } = "";
    public PersonId First { get; private set; }
    public PersonId Second { get; private set; }
    public IServiceProvider Services => _factory.Services;
    public IPlaywright Playwright { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Seed:SampleClub", "false")
            .UseSetting("Organiser:SetupToken", Token)
            .UseSetting("Club:Name", ClubName)
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        BaseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');

        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            async Task<PersonId> Account(string email, string name)
            {
                var id = (await sp.GetRequiredService<ISignIn>().SignInAsync(DevelopmentSignIn.Provider, email, SignInEmail.Verified(email), name, default)).Value!.Id;
                sp.GetRequiredService<DevAccounts>().All.Add(id);
                return id;
            }

            First = await Account("fiona@example.test", "Fiona First");
            Second = await Account("sid@example.test", "Sid Second");
        }

        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync();
    }

    public async Task<RoleDto?> RoleAsync(PersonId person)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetRoleAsync(person, default);
    }

    public async Task<ClubSettingsDto> SettingsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMembershipQueries>().GetClubSettingsAsync(default);
    }

    public async ValueTask DisposeAsync()
    {
        await Browser.DisposeAsync();
        Playwright.Dispose();
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_db);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class FirstRunAppCollection : ICollectionFixture<FirstRunApp>
{
    public const string Name = "first-run-app";
}

/// <summary>
/// FR-035, FR-036 (T088): the deployment's one-time setup link. A wrong token finds nothing; the first person
/// to open the right one signs in and becomes the club's first organiser, the club taking its name from
/// configuration; the link then refuses everyone, the next person included.
/// </summary>
[Collection(FirstRunAppCollection.Name)]
public class FirstRunTests(FirstRunApp app)
{
    [Fact]
    public async Task The_setup_link_makes_the_first_organiser_once_and_is_refused_after()
    {
        var wrong = await (await app.Browser.NewContextAsync()).NewPageAsync();
        var missing = await wrong.GotoAsync(app.BaseUrl + "/setup/not-the-token");
        Assert.Equal(404, missing!.Status);

        // The first person opens the link, signs in, and, with no club name yet, lands on Club settings (Q3, 2026-12-10).
        var first = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await first.GotoAsync(app.BaseUrl + "/setup/" + FirstRunApp.Token);
        await first.GetByRole(AriaRole.Button, new() { Name = "Fiona First" }).ClickAsync();
        await first.WaitForURLAsync(new Regex("/organiser/club$"));
        Assert.Equal(RoleDto.Organiser, await app.RoleAsync(app.First));
        // Whoever runs first run is the club's system admin (FR-050, T212): the header shows Admin.
        await Assertions.Expect(first.GetByRole(AriaRole.Navigation, new() { Name = "Main" }).GetByRole(AriaRole.Link, new() { Name = "Admin" })).ToBeVisibleAsync();
        var settings = await app.SettingsAsync();
        Assert.True(settings.SetUpComplete);
        Assert.NotEqual(FirstRunApp.ClubName, settings.Name);

        // Used once: the next person is refused and gets no role.
        var second = await (await app.Browser.NewContextAsync()).NewPageAsync();
        await second.GotoAsync(app.BaseUrl + "/setup/" + FirstRunApp.Token);
        await second.WaitForURLAsync(new Regex("/notice/already-set-up$"));
        await Assertions.Expect(second.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("already set up");
        Assert.Null(await app.RoleAsync(app.Second));

        // Opening it again as the first organiser changes nothing either.
        await first.GotoAsync(app.BaseUrl + "/setup/" + FirstRunApp.Token);
        await first.WaitForURLAsync(new Regex("/notice/already-set-up$"));
        Assert.Equal(RoleDto.Organiser, await app.RoleAsync(app.First));
    }
}
