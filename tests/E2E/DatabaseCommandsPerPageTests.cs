using System.Globalization;
using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// #45: opening a page takes at most so many database commands, for each kind of person who can open it. What is counted is
/// everything the server does for it: the first answer, the live page's own reading, and every API read of both. A page
/// added later has to be given its number here. That a read takes no more as the club grows is
/// DatabaseCommandsDoNotGrowTests'.
/// </summary>
public sealed partial class DatabaseCommandsPerPageTests(ITestOutputHelper output) : IAsyncLifetime
{
    private const string Visitor = "Visitor", Named = "Visitor with a name", Member = "Member", Organiser = "Organiser", SystemAdmin = "System admin";

    /// <summary>The most each page takes, for each kind of person. Lower a number when a page takes less; raising one makes the page slower.</summary>
    private static readonly Dictionary<string, Dictionary<string, int>> Most = new()
    {
        ["/"] = Anyone(22, 24, 21, 29, 31),
        ["/n/{Link}"] = Anyone(18, 20, 32, 32, 32),
        ["/n/{Link}/nights/{NightId:guid}?view=guided"] = Anyone(26, 26, 50, 50, 50),
        ["/n/{Link}/nights/{NightId:guid}?view=whole-night"] = Anyone(44, 52, 80, 80, 80),
        ["/n/{Link}/nights/{NightId:guid}/picks/{PersonId:guid}"] = Anyone(24, 38, 56, 60, 60),
        ["/n/{Link}/nights/{NightId:guid}/tables"] = Anyone(6, 6, 20, 20, 20),
        ["/collection"] = Anyone(15, 17, 31, 31, 31),
        ["/past-nights"] = SignedIn(40),
        ["/past-nights/{Date}"] = SignedIn(33),
        ["/stats"] = SignedIn(25),
        ["/me"] = SignedIn(37),
        ["/me/notifications"] = new(SignedIn(35)) { [Named] = 5 },
        ["/me/ai-assistant"] = SignedIn(5),
        ["/organiser"] = Organisers(39),
        ["/organiser/nights"] = Organisers(39),
        ["/organiser/nights/new"] = Organisers(23),
        ["/organiser/build-tables"] = Organisers(53),
        ["/organiser/nights/{NightId:guid}/print"] = Organisers(18),
        ["/organiser/series"] = Organisers(33),
        ["/organiser/club"] = Organisers(41),
        ["/organiser/policies"] = Organisers(21),
        ["/organiser/series/{SeriesId:guid}/policies"] = Organisers(19),
        ["/organiser/nights/{NightId:guid}/policies"] = Organisers(19),
        ["/organiser/members"] = Organisers(37),
        ["/organiser/audit"] = Organisers(46),
        ["/admin/theme"] = SystemAdmins(17),
        ["/admin/email"] = SystemAdmins(17),
        ["/admin/import"] = SystemAdmins(15),
        ["/admin/export"] = SystemAdmins(25),
        ["/admin/backups"] = SystemAdmins(17),
        ["/admin/people"] = SystemAdmins(21),
    };

    private static Dictionary<string, int> Anyone(int visitor, int named, int member, int organiser, int systemAdmin) =>
        new() { [Visitor] = visitor, [Named] = named, [Member] = member, [Organiser] = organiser, [SystemAdmin] = systemAdmin };

    private static Dictionary<string, int> SignedIn(int most) => new() { [Member] = most, [Organiser] = most, [SystemAdmin] = most };

    private static Dictionary<string, int> Organisers(int most) => new() { [Organiser] = most, [SystemAdmin] = most };

    private static Dictionary<string, int> SystemAdmins(int most) => new() { [SystemAdmin] = most };

    /// <summary>Addresses that only send you on to a page above, or that say one thing and read nothing of the club.</summary>
    private static readonly HashSet<string> NotPages =
    [
        "/{*path:nonfile}", "/error", "/not-found", "/notice/{Code}", "/host-call", "/me/channels", "/me/emails",
        "/n/{Link}/nights/{NightId:guid}/host", "/organiser/seating",
    ];

    private readonly string _db = Path.Combine(Path.GetTempPath(), $"bgc-commands-{Guid.NewGuid():N}.db");
    private readonly CommandsOfAnswers _commands = new();
    private WebApplicationFactory<Program> _factory = null!;
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private string _baseUrl = "";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Every_page_has_its_number()
    {
        var pages = GameKnights.Web.ScreenAssemblies.All.Append(typeof(GameKnights.Web.ScreenAssemblies).Assembly)
            .SelectMany(a => a.GetTypes()).SelectMany(t => t.GetCustomAttributesData())
            .Where(a => a.AttributeType.FullName == "Microsoft.AspNetCore.Components.RouteAttribute")
            .Select(a => (string)a.ConstructorArguments[0].Value!).ToHashSet();

        Assert.Equal(pages.Except(NotPages).Order(), Most.Keys.Select(p => p.Split('?')[0]).Distinct().Order());
    }

    [Fact]
    public async Task No_page_takes_more_database_commands_than_its_number()
    {
        var club = await SetUpAsync();
        var over = new List<string>();
        foreach (var kind in new[] { Visitor, Named, Member, Organiser, SystemAdmin })
        {
            var context = await _browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 800 } });
            var person = await ArriveAsync(context, kind, club);
            foreach (var (page, most) in Most)
            {
                if (!most.TryGetValue(kind, out var allowed))
                {
                    continue;
                }

                var took = await OpenAsync(context, Address(page, club, person));
                output.WriteLine($"{took,4} of {allowed,4}  {kind}: {page}");
                if (took > allowed)
                {
                    over.Add($"{kind}: {page} took {took}, at most {allowed}");
                }
            }

            await context.CloseAsync();
        }

        Assert.True(over.Count == 0, "These pages take more database commands than they may:\n" + string.Join("\n", over));
    }

    private sealed record Club(string Link, Guid Night, Guid PastNight, DateOnly PastDate, Guid Series, IReadOnlyDictionary<string, Guid> Accounts);

    /// <summary>The sample club with a past night whose tables are out, and a series.</summary>
    private async Task<Club> SetUpAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var accounts = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).ToDictionary(p => p.DisplayName, p => p.Id);
        var (alex, casey, dana) = (accounts["Alex Organiser"], accounts["Casey Host"], accounts["Dana Player"]);
        var night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;
        var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct))[0].GameId;
        var date = new DateOnly(2024, 3, 4);
        var past = Ok(await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
            new PastNight(date, new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 2, [alex, casey, dana]), alex, Ct));
        Ok(await sp.GetRequiredService<IRecordPastTables>().RecordAsync(past.Id, [new PastTable(game, casey, 2, 4, [casey, dana])], alex, Ct));
        var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60);
        var series = Ok(await sp.GetRequiredService<IScheduleNights>().CreateSeriesAsync(
            new SeriesRequest("Weekly", first.DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", null, first, null, null), alex, Ct)).Id;
        var link = Uri.EscapeDataString(await sp.GetRequiredService<IClubLink>().GetTokenAsync(Ct));
        return new(link, night.Value, past.Id.Value, date, series, accounts.ToDictionary(a => a.Key, a => a.Value.Value));
    }

    private static T Ok<T>(Result<T> r) => r.IsSuccess ? r.Value! : throw new InvalidOperationException(r.Refusal!.Message);

    /// <summary>A browser as this kind of person has it: signed in, or with the club's link and a name of its own. Whose picks it opens.</summary>
    private async Task<Guid> ArriveAsync(IBrowserContext context, string kind, Club club)
    {
        var account = kind switch { Member => "Dana Player", Organiser => "Blair Organiser", SystemAdmin => "Alex Organiser", _ => null };
        if (account is not null)
        {
            await context.APIRequest.PostAsync($"{_baseUrl}/dev/sign-in/{club.Accounts[account]}");
            return club.Accounts[account];
        }

        var page = await context.NewPageAsync();
        await page.GotoAsync($"{_baseUrl}/n/{club.Link}/nights/{club.Night}?view=guided");
        await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync();
        var person = club.Accounts["Dana Player"];
        if (kind == Named)
        {
            await JoinStep.AddNameAndPickAsync(page, "Quinn");
            person = Guid.Parse(new Uri(page.Url).AbsolutePath.Split('/')[^1]);
        }

        await _commands.QuietAsync(Ct);
        await page.CloseAsync();
        return person;
    }

    private static string Address(string page, Club club, Guid person) => page
        .Replace("{Link}", club.Link)
        .Replace("{PersonId:guid}", person.ToString())
        .Replace("{SeriesId:guid}", club.Series.ToString())
        .Replace("{Date}", club.PastDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
        // Tables are read for a night whose tables are out.
        .Replace("{NightId:guid}", (page.EndsWith("/tables", StringComparison.Ordinal) ? club.PastNight : club.Night).ToString());

    /// <summary>Opens a page, lets it go live and finish reading, and says how many commands all of it took.</summary>
    private async Task<int> OpenAsync(IBrowserContext context, string address)
    {
        var before = _commands.Total;
        var page = await context.NewPageAsync();
        await page.GotoAsync(_baseUrl + address);
        if (await page.Locator("[data-live]").CountAsync() > 0)
        {
            await Assertions.Expect(page.Locator("[data-live=true]").First).ToBeAttachedAsync(new() { Timeout = 20_000 });
        }

        await _commands.QuietAsync(Ct);
        var took = _commands.Total - before;
        await page.CloseAsync();
        return took;
    }

    public async ValueTask InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseEnvironment("Development")
            .UseSetting("urls", "http://127.0.0.1:0")
            .UseSetting("Workers:Enabled", "false")
            .UseSetting("Logging:LogLevel:Default", "Warning")
            .UseSetting("Backups:Folder", _db + ".backups")
            .UseSetting("Database:Sqlite", $"Data Source={_db}")
            .ConfigureServices(s => s.AddSingleton<IStartupFilter>(_commands)));
        _factory.UseKestrel(0);
        _factory.StartServer();
        _baseUrl = _factory.ClientOptions.BaseAddress.ToString().TrimEnd('/');
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        _playwright.Dispose();
        await _factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_db); } catch (IOException) { }
        try { if (Directory.Exists(_db + ".backups")) Directory.Delete(_db + ".backups", true); } catch (IOException) { }
    }

    /// <summary>Adds up the database commands each answer says it took, in its Server-Timing header.</summary>
    private sealed partial class CommandsOfAnswers : IStartupFilter
    {
        private int _total;
        private int _open;
        private long _last = Environment.TickCount64;

        public int Total => Volatile.Read(ref _total);

        [GeneratedRegex(@"desc=""(\d+) commands""")]
        private static partial Regex Commands();

        /// <summary>Waits until nothing has been asked of the API, or been left unanswered, for half a second.</summary>
        public async Task QuietAsync(CancellationToken ct)
        {
            Interlocked.Exchange(ref _last, Environment.TickCount64);
            while (Volatile.Read(ref _open) > 0 || Environment.TickCount64 - Interlocked.Read(ref _last) < 500)
            {
                await Task.Delay(50, ct);
            }
        }

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, rest) =>
            {
                // A page says goodbye as it closes, which can arrive while the next one opens.
                if (context.Request.Path.StartsWithSegments("/_blazor/disconnect", StringComparison.Ordinal))
                {
                    await rest(context);
                    return;
                }

                // Registered before the app's own, so it runs after the app has written its header.
                context.Response.OnStarting(() =>
                {
                    if (Commands().Match(context.Response.Headers["Server-Timing"].ToString()) is { Success: true } m)
                    {
                        Interlocked.Add(ref _total, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
                    }

                    return Task.CompletedTask;
                });

                // The live connection stays open as long as its page does.
                var waitedFor = !context.Request.Path.StartsWithSegments("/_blazor", StringComparison.Ordinal);
                if (waitedFor)
                {
                    Interlocked.Increment(ref _open);
                }

                try
                {
                    await rest(context);
                }
                finally
                {
                    if (waitedFor)
                    {
                        Interlocked.Decrement(ref _open);
                        Interlocked.Exchange(ref _last, Environment.TickCount64);
                    }
                }
            });
            next(app);
        };
    }
}
