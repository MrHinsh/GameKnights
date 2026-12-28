using System.Diagnostics;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Workers.Dispatch;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// #45: saving a pick takes the same number of database commands however many people have the night open, on any of the pages
/// that show it. SavedPicksReachOpenPagesTests checks that the pages show the pick; this counts what it cost, all of the app's
/// commands together, whoever sent them.
/// </summary>
public sealed class PeopleLookingDoNotAddCommandsTests(ITestOutputHelper output) : IAsyncLifetime
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-looking-{Guid.NewGuid():N}.db");
    private readonly Commands _commands = new();
    private WebApplicationFactory<Program> _factory = null!;
    private IDisposable _listening = null!;
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private string _baseUrl = "";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_pick_takes_the_same_number_of_commands_however_many_are_looking()
    {
        // Both are coming from the start, so each pick is saved in a club of the same size. The first pick may do once-only work.
        var (first, second, third) = (await ComingAsync("Picks First"), await ComingAsync("Picks Second"), await ComingAsync("Picks Third"));
        await DeliverAsync();
        await PickAsync(first);

        var none = await PickAsync(second);
        var pages = new List<IPage>();
        foreach (var path in await PathsAsync())
        {
            for (var i = 0; i < 3; i++)
            {
                pages.Add(await OpenAsync(path));
            }
        }

        await QuietAsync();
        var many = await PickAsync(third);
        output.WriteLine($"{none} commands with nobody looking, {many} with {pages.Count} pages open");
        // The pages heard it: a pick nobody was told of would cost nothing too.
        await Assertions.Expect(pages[0].Locator("tr").Filter(new() { HasText = "Picks Third" })).ToContainTextAsync(_picked);
        Assert.True(none > 0);
        Assert.Equal(none, many);
    }

    private string _picked = "";

    /// <summary>The Night page, Sheet view, My picks and the nights list.</summary>
    private async Task<string[]> PathsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var link = "/n/" + Uri.EscapeDataString(await sp.GetRequiredService<IClubLink>().GetTokenAsync(Ct));
        var night = $"{link}/nights/{(await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id.Value}";
        var dana = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Dana Player").Id;
        return [night + "?view=guided", night + "?view=whole-night", $"{night}/picks/{dana.Value}", link];
    }

    private async Task<IPage> OpenAsync(string path)
    {
        var page = await (await _browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } })).NewPageAsync();
        await page.GotoAsync(_baseUrl + path);
        await Assertions.Expect(page.Locator("[data-sheet-live=true], [data-live=true]").First).ToBeAttachedAsync();
        return page;
    }

    private async Task<PersonId> ComingAsync(string name)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var person = (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync(name, null, Channel.OpenLink, Ct)).Value!.Id;
        var coming = await sp.GetRequiredService<IRegister>().RegisterAsync(night, person, person, Channel.OpenLink, Ct);
        Assert.True(coming.IsSuccess, coming.Refusal?.Message);
        return person;
    }

    /// <summary>Saves a pick, lets every open page hear of it and finish, and says how many commands all of it took.</summary>
    private async Task<int> PickAsync(PersonId person)
    {
        GameNightId night;
        GameDto game;
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
            var offered = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct)).Select(o => o.GameId);
            game = (await sp.GetRequiredService<IGameQueries>().GetManyAsync(offered, Ct)).Values.OrderBy(g => g.Name).First();
        }

        _picked = game.Name;
        await QuietAsync();
        var before = _commands.Sent;
        using (var scope = _factory.Services.CreateScope())
        {
            var cast = await scope.ServiceProvider.GetRequiredService<IRankOfferedGames>().CastAsync(night, person, [game.Id], [], [], null, Channel.OpenLink, Ct);
            Assert.True(cast.IsSuccess, cast.Refusal?.Message);
        }

        await DeliverAsync();
        await QuietAsync();
        return _commands.Sent - before;
    }

    private Task<int> DeliverAsync() => _factory.Services.GetRequiredService<OutboxDispatcher>().DispatchPendingAsync(Ct);

    /// <summary>Waits until the app has sent its database nothing for a second.</summary>
    private async Task QuietAsync()
    {
        for (var (sent, quiet) = (-1, 0); quiet < 5;)
        {
            await Task.Delay(200, Ct);
            var now = _commands.Sent;
            quiet = now == sent ? quiet + 1 : 0;
            sent = now;
        }
    }

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", "Warning")
            .UseSetting("Backups:Folder", _db + ".backups")
            .UseSetting("Database:Sqlite", $"Data Source={_db}"));
        _factory.UseKestrel(0);
        _factory.StartServer();
        _baseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        _commands.File = _db;
        _listening = DiagnosticListener.AllListeners.Subscribe(_commands);
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        _playwright.Dispose();
        _listening.Dispose();
        _commands.Dispose();
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_db); } catch (IOException) { }
        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }
    }

    /// <summary>Counts every command sent to this app's own database file; other tests' apps run beside it.</summary>
    private sealed class Commands : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly List<IDisposable> _listening = [];
        private int _sent;

        public string File { get; set; } = "";

        public int Sent => Volatile.Read(ref _sent);

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == DbLoggerCategory.Name)
            {
                lock (_listening)
                {
                    _listening.Add(value.Subscribe(this));
                }
            }
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Key == RelationalEventId.CommandExecuting.Name && value.Value is CommandEventData { Command.Connection: { } connection } && connection.DataSource == File)
            {
                Interlocked.Increment(ref _sent);
            }
        }

        public void OnCompleted() { }
        public void OnError(Exception error) { }

        public void Dispose()
        {
            lock (_listening)
            {
                _listening.ForEach(l => l.Dispose());
            }
        }
    }
}
