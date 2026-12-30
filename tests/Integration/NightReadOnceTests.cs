using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Data;
using GameKnights.Seating.Contracts;
using GameKnights.Seating.Data;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Data;
using GameKnights.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

public sealed class NightReadsApp : ClubApp
{
    public CommandLog Nights { get; } = new();
    public CommandLog Seating { get; } = new();
    public CommandLog Selection { get; } = new();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.ConfigureDbContext<GameNightsDbContext>(o => o.AddInterceptors(Nights));
        services.ConfigureDbContext<SeatingDbContext>(o => o.AddInterceptors(Seating));
        services.ConfigureDbContext<SelectionDbContext>(o => o.AddInterceptors(Selection));
    }
}

/// <summary>#45: a page's one API request reads who is coming to a night, and the night's published tables, no more often than it needs.</summary>
public sealed class NightReadOnceTests : IAsyncLifetime
{
    // A club of its own for each test, as some publish the night's tables.
    private readonly NightReadsApp app = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => app.InitializeAsync();

    public ValueTask DisposeAsync() => app.DisposeAsync();

    /// <summary>
    /// The numbers come from the registrations that say who has picked. Home also has the organiser's own ballot worked out, which
    /// asks whether they are coming.
    /// </summary>
    [Theory]
    [InlineData("/api/dashboard", 1)]
    [InlineData("/api/night-control", 1)]
    [InlineData("/api/home", 2)]
    public async Task An_organisers_page_reads_who_is_coming_once(string path, int most)
    {
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var read = (await AskAsync(organiser, path)).Registrations;
        Assert.InRange(read.Count, 1, most);
        Assert.DoesNotContain(read, r => r.Sql.Contains("COUNT(", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_members_Home_reads_nobody_elses_registration()
    {
        using var member = await app.SignedInAsync("Dana Player");
        var read = (await AskAsync(member, "/api/home")).Registrations;
        Assert.NotEmpty(read);
        Assert.All(read, r => Assert.Matches("COUNT|EXISTS", r.Sql));
    }

    /// <summary>That nothing is published is known from looking for the person's table.</summary>
    [Fact]
    public async Task Where_someone_sits_is_one_read_before_the_tables_are_out()
    {
        using var member = await app.SignedInAsync("Dana Player");
        Assert.Single((await AskAsync(member, $"/api/me/nights/{app.Night.Value}/table")).Published);
    }

    [Fact]
    public async Task Home_reads_the_published_tables_once()
    {
        await PublishAsync();
        using var member = await app.SignedInAsync("Dana Player");
        Assert.Single((await AskAsync(member, "/api/home")).Published);
    }

    [Fact]
    public async Task The_Night_page_counts_the_published_tables_and_reads_none()
    {
        await PublishAsync();
        using var member = await app.SignedInAsync("Dana Player");
        var counted = Assert.Single((await AskAsync(member, $"{app.NightPath}?openAs=guided")).Published);
        Assert.Contains("json_array_length", counted.Sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_registrations_CSV_reads_no_tables()
    {
        await PublishAsync();
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var path = $"/api/game-nights/{app.Night.Value}/exports/registrations.csv";
        Assert.Empty((await AskAsync(organiser, path)).Published);

        // What it does write is read. The nominations, once, say which ballots count.
        Assert.Single(app.Selection.Queries, q => q.Sql.Contains("\"selection_Nomination\"", StringComparison.Ordinal));
        Assert.Contains(app.Nights.Queries, q => q.Sql.Contains("\"gamenights_Registration\"", StringComparison.Ordinal));
        Assert.Contains(app.Selection.Queries, q => q.Sql.Contains("\"selection_Ballot\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_tables_CSV_reads_no_registrations_and_no_ballots()
    {
        await PublishAsync();
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var read = await AskAsync(organiser, $"/api/game-nights/{app.Night.Value}/exports/tables.csv");
        Assert.Empty(read.Registrations);
        Assert.DoesNotContain(app.Selection.Queries, q => q.Sql.Contains("\"selection_Ballot\"", StringComparison.Ordinal));

        // What it does write is read.
        Assert.Single(read.Published);
        Assert.Contains(app.Selection.Queries, q => q.Sql.Contains("\"selection_Nomination\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Tables_History_reads_no_ballots()
    {
        await PublishAsync();
        using var organiser = await app.SignedInAsync("Alex Organiser");
        var path = $"/api/game-nights/{app.Night.Value}/seating/builds";
        Assert.Contains("Points (Borda)", await organiser.GetStringAsync(new Uri(path, UriKind.Relative), Ct), StringComparison.Ordinal);
        await AskAsync(organiser, path);
        Assert.Empty(app.Selection.Queries);
    }

    /// <summary>The nights fixed before the club's defaults change: the database finds the cancelled ones from today on, and no other is read.</summary>
    [Fact]
    public async Task The_nights_open_or_restorable_are_found_in_the_database()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        async Task<GameNightId> CancelledAsync(int inDays)
        {
            using var scope = app.Services.CreateScope();
            var schedule = scope.ServiceProvider.GetRequiredService<IScheduleNights>();
            var alex = app.Accounts["Alex Organiser"];
            var night = await schedule.CreateOneOffAsync(new OneOffNightRequest(today.AddDays(90), new TimeOnly(19, 0), null, null, null, null), alex, Ct);
            Assert.True(night.IsSuccess, night.Refusal?.Message);
            Assert.True((await schedule.CancelAsync(night.Value!.Id, alex, Ct)).IsSuccess);
            var db = scope.ServiceProvider.GetRequiredService<GameNightsDbContext>();
            db.Entry(await db.GameNights.SingleAsync(n => n.Id == night.Value.Id, Ct)).Property(n => n.Date).CurrentValue = today.AddDays(inDays);
            await db.SaveChangesAsync(Ct);
            return night.Value.Id;
        }

        var (past, coming) = (await CancelledAsync(-10), await CancelledAsync(10));
        using var read = app.Services.CreateScope();
        app.Nights.Clear();
        app.Nights.Recording = true;
        var found = (await read.ServiceProvider.GetRequiredService<IGameNightQueries>().GetOpenOrRestorableAsync(Ct)).Select(n => n.Id).ToList();
        app.Nights.Recording = false;

        Assert.Contains(app.Night, found);
        Assert.Contains(coming, found);
        Assert.DoesNotContain(past, found);
        Assert.All(app.Nights.Queries.Where(q => q.Sql.Contains("FROM \"gamenights_GameNight\"", StringComparison.Ordinal)),
            q => Assert.Matches("WHERE [^;]*\"Status\"", q.Sql));
    }

    private async Task PublishAsync()
    {
        using var scope = app.Services.CreateScope();
        var alex = app.Accounts["Alex Organiser"];
        Assert.True((await scope.ServiceProvider.GetRequiredService<IControlPhases>().CloseAsync(app.Night, "Voting", alex, Ct)).IsSuccess);
        var arrange = scope.ServiceProvider.GetRequiredService<IArrangeSeating>();
        Assert.True((await arrange.BuildAsync(app.Night, "Borda", null, alex, Ct)).IsSuccess);
        Assert.True((await arrange.PublishAsync(app.Night, alex, Ct)).IsSuccess);
    }

    /// <summary>What the second asking reads of this night: the first may do once-only work.</summary>
    private async Task<(List<CommandLog.Query> Registrations, List<CommandLog.Query> Published)> AskAsync(HttpClient client, string path)
    {
        (await client.GetAsync(new Uri(path, UriKind.Relative), Ct)).EnsureSuccessStatusCode().Dispose();
        app.Nights.Clear();
        app.Seating.Clear();
        app.Selection.Clear();
        app.Nights.Recording = app.Seating.Recording = app.Selection.Recording = true;
        using var answer = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
        app.Nights.Recording = app.Seating.Recording = app.Selection.Recording = false;
        answer.EnsureSuccessStatusCode();
        return (OfTheNight(app.Nights, "\"gamenights_Registration\""), OfTheNight(app.Seating, "\"Published\""));
    }

    private List<CommandLog.Query> OfTheNight(CommandLog log, string named) =>
        [.. log.Queries.Where(q => q.Sql.Contains(named, StringComparison.OrdinalIgnoreCase)
            && q.Values.Any(v => v.Value?.ToString()?.Contains(app.Night.Value.ToString(), StringComparison.OrdinalIgnoreCase) == true))];
}
