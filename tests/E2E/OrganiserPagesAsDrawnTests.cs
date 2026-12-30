using System.Reflection;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Razor.Pages.Organiser;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Razor.Pages.Organiser;
using GameKnights.SharedKernel;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

namespace GameKnights.Tests.E2E;

/// <summary>Build tables and Night control as their boards draw them (#113), drawn with no browser.</summary>
public class OrganiserPagesAsDrawnTests
{
    private static readonly PersonView Ann = new(Guid.NewGuid(), "Ann", true), Bea = new(Guid.NewGuid(), "Bea", true), Cy = new(Guid.NewGuid(), "Cy", true);

    /// <summary>BuildTables.js: a game whose host already runs a table can't be added, so it comes after every game that can.</summary>
    [Fact]
    public async Task Add_a_table_lists_the_games_that_can_run_first_then_by_points()
    {
        await using var page = await OpenAsync<BuildTables>(name => name == nameof(IClubApi.GetSeatingAsync) ? Answer(Night(new(), null)) : null);

        await page.ClickAsync("＋ Table");

        var menu = page.Text()[page.Text().LastIndexOf("Add a table for…", StringComparison.Ordinal)..];
        string[] games = ["Brass", "Catan", "Dune"];
        Assert.Equal(["Dune", "Catan", "Brass"], games.OrderBy(g => menu.IndexOf(g, StringComparison.Ordinal)));
        Assert.All(games, g => Assert.Contains(g, menu));
    }

    [Fact]
    public async Task After_a_refused_tick_the_boxes_show_what_the_night_now_has()
    {
        var reads = 0;
        await using var page = await OpenAsync<BuildTables>(name => name switch
        {
            nameof(IClubApi.GetSeatingAsync) => Answer(reads++ == 0 ? Night(new(), 2) : Night(new(9, 7, 5, 4), 6)),
            nameof(IClubApi.AddTableAsync) => Task.FromResult(ApiResult<SeatingView>.Fail("table-limit", "The limit is reached.")),
            _ => null,
        });
        await page.ClickAsync("☰ Games by points ");
        Assert.Equal("2", page.Value("gamescount"));

        await page.ChangeAsync("Run Dune", true);

        Assert.Equal(2, reads);
        Assert.Equal("6 9 7 5 4", $"{page.Value("gamescount")} {page.Value("p1")} {page.Value("p2")} {page.Value("p3")} {page.Value("pok")}");
    }

    [Fact]
    public async Task After_a_change_to_the_teaching_the_boxes_show_what_the_night_now_has()
    {
        var reads = 0;
        await using var page = await OpenAsync<BuildTables>(name => name switch
        {
            nameof(IClubApi.GetSeatingAsync) => Answer(reads++ == 0 ? Night(new(), 2) : Night(new(9, 7, 5, 4), 6)),
            nameof(IClubApi.SetTableTeachAsync) => Task.FromResult(new ApiResult<HostCallView>(null)),
            _ => null,
        });
        await page.ClickAsync("☰ Games by points ");
        await page.ClickAsync("Teaching…");

        await page.ClickAsync("Table teach on");

        Assert.Equal(2, reads);
        Assert.Equal("6 9 7 5 4", $"{page.Value("gamescount")} {page.Value("p1")} {page.Value("p2")} {page.Value("p3")} {page.Value("pok")}");
    }

    /// <summary>NightControl.dc.html, "The whole night".</summary>
    [Fact]
    public async Task Night_control_says_what_moving_keeps_in_the_boards_words()
    {
        var night = new NightDetailView(Guid.NewGuid(), null, new(2026, 1, 5), new(19, 0), new(23, 0), "Hall", null, 0, true, 0,
            [new("Voting", "Voting", "Pending", null, null, "", "", false)]);
        await using var page = await OpenAsync<Nights>(name => name switch
        {
            nameof(IClubApi.GetNightControlAsync) => Answer(new NightControlView("Club", "Europe/London", [new(night.Id, night.Date, "Voting", "Scheduled")], night)),
            nameof(IClubApi.WatchNight) => new MemoryStream(),
            _ => null,
        });

        Assert.Contains("Moving keeps everyone's registrations and picks.", page.Text());
        Assert.DoesNotContain("sign-ups and votes", page.Text());
    }

    /// <summary>A new night's phases are set up just after it is made: the live page reads once more for them, the first draw on the server does not.</summary>
    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 1)]
    public async Task A_night_is_read_again_only_on_the_live_page_and_only_with_no_phases_yet(bool live, bool phasesAlready, int expected)
    {
        var night = new NightDetailView(Guid.NewGuid(), null, new(2026, 1, 5), new(19, 0), new(23, 0), "Hall", null, 0, true, 0, []);
        var withPhases = night with { Phases = [new("Voting", "Voting phase", "Pending", null, null, "", "", false)] };
        var reads = 0;
        await using var page = await OpenAsync<Nights>(name => name switch
        {
            nameof(IClubApi.GetNightControlAsync) => Answer(new NightControlView("Club", "Europe/London", [new(night.Id, night.Date, "One-off", "Scheduled")], reads++ == 0 && !phasesAlready ? night : withPhases)),
            nameof(IClubApi.WatchNight) => new MemoryStream(),
            _ => null,
        }, live, "http://localhost/organiser/nights?night=" + night.Id);

        await Task.Delay(2000, TestContext.Current.CancellationToken);

        Assert.Equal(expected, reads);
        Assert.Equal(live, page.Text().Contains("Voting phase"));
    }

    /// <summary>Ann runs Azul and also offers Brass, the game with the most points of those not running.</summary>
    private static SeatingView Night(PointsPerRank points, int? gamesToRun)
    {
        OfferPointsView Offer(string game, PersonView host, decimal of, bool runs = false) => new(Guid.NewGuid(), Guid.NewGuid(), game, host, of, runs, [], [], [], []);
        var azul = Offer("Azul", Ann, 10, runs: true);
        var build = new BuildTablesView(points, null, [new("ByHand", "By hand", "By hand.")], "ByHand",
            [azul, Offer("Brass", Ann, 9), Offer("Dune", Cy, 5), Offer("Catan", Bea, 3)], [], GamesToRun: gamesToRun);
        return new(Guid.NewGuid(), "Club", new(2026, 1, 5), build,
            [new(1, azul.GameId, "Azul", Ann, 2, 4, [new(Ann.Id, "Ann", true, false, [])], 10, ["Host"], OfferId: azul.OfferId)], [], [], [], false, false, null, "/tables");
    }

    private static Task<ApiResult<T>> Answer<T>(T value) => Task.FromResult(ApiResult<T>.Success(value));

    private static async Task<LiveComponent> OpenAsync<TPage>(Func<string, object?> answers, bool live = false, string address = "http://localhost/organiser") where TPage : IComponent
    {
        var api = DispatchProxy.Create<IClubApi, Club>();
        ((Club)(object)api).Answers = answers;
        var page = new LiveComponent(new ServiceCollection().AddSingleton(api).AddSingleton<NavigationManager>(new Here(address)).AddSupplyValueFromQueryProvider().AddSingleton<IJSRuntime, NoScript>()
            .AddSingleton(TimeProvider.System).AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider()) { Interactive = live };
        await page.StartAsync<TPage>([]);
        await page.SettleAsync();
        Assert.Null(page.Ended);
        return page;
    }

    /// <summary>The answers given, by the operation's name; one with no answer (null) is still on its way.</summary>
    public class Club : DispatchProxy
    {
        public Func<string, object?> Answers { get; set; } = _ => null;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Answers(targetMethod!.Name) ?? Waiting(targetMethod.ReturnType);

        private static object Waiting(Type task)
        {
            var source = Activator.CreateInstance(typeof(TaskCompletionSource<>).MakeGenericType(task.GetGenericArguments()))!;
            return source.GetType().GetProperty("Task")!.GetValue(source)!;
        }
    }

    private sealed class Here : NavigationManager
    {
        public Here(string address) => Initialize("http://localhost/", address);
    }
}
