using System.Globalization;
using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #45: a read takes the same number of database commands however much the club holds. Every GET of the API is asked
/// once at one size and once at twice that size; a route added later is covered without changing this test.
/// Counts, not time: the counts come from the app's own Server-Timing header.
/// </summary>
public abstract partial class DatabaseCommandsDoNotGrowTests : IClassFixture<ClubApp>
{
    private readonly ClubApp _app;
    private readonly ITestOutputHelper _output;

    protected DatabaseCommandsDoNotGrowTests(ClubApp app, ITestOutputHelper output) => (_app, _output) = (app, output);

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static readonly DateOnly FirstPast = new(2015, 1, 5);

    private int _next;

    /// <summary>Adds more of one thing the club holds.</summary>
    protected abstract Task GrowAsync(IServiceProvider sp, PersonId organiser, int count);

    [GeneratedRegex(@"desc=""(\d+) commands""")]
    private static partial Regex Commands();

    [Fact]
    public async Task Every_read_takes_the_same_number_of_database_commands_at_twice_the_size()
    {
        using var client = await _app.SignedInAsync("Alex Organiser");
        var me = _app.Accounts["Alex Organiser"];
        await GrowBy(me, 6);
        var small = await CountAsync(client, me);
        await GrowBy(me, 6);
        var large = await CountAsync(client, me);

        foreach (var (route, count) in large.OrderByDescending(r => r.Value - small[r.Key]).ThenByDescending(r => r.Value))
        {
            _output.WriteLine($"{small[route],5} {count,5} {count - small[route],5}  {route}");
        }

        var grew = large.Where(r => r.Value > small[r.Key]).Select(r => $"{r.Key}: {small[r.Key]} then {r.Value}").ToList();
        Assert.True(grew.Count == 0, "These reads take more database commands as the club grows:\n" + string.Join("\n", grew));
    }

    private async Task GrowBy(PersonId organiser, int count)
    {
        using var scope = _app.Services.CreateScope();
        await GrowAsync(scope.ServiceProvider, organiser, count);
        await _app.DeliverAsync();
    }

    private async Task<SortedDictionary<string, int>> CountAsync(HttpClient client, PersonId me)
    {
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var pattern in _app.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/')).Where(p => p.StartsWith("/api/", StringComparison.Ordinal)).Distinct())
        {
            var path = pattern.Replace("{link}", Uri.EscapeDataString(_app.Link))
                .Replace("{date}", FirstPast.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                .Replace("{personId:guid}", me.Value.ToString());
            path = Regex.Replace(path, @"\{(nightId|id):guid\}", _app.Night.Value.ToString());
            if (path.Contains('{') || path.Contains("/search"))
            {
                continue;
            }

            (await client.GetAsync(new Uri(path, UriKind.Relative), Ct)).Dispose(); // The first call may do once-only work.
            using var answer = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
            if (answer.IsSuccessStatusCode && Commands().Match(string.Join(",", answer.Headers.GetValues("Server-Timing"))) is { Success: true } m)
            {
                counts[pattern] = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            }
        }

        // Past nights again, as a search through every night and as the largest page.
        foreach (var path in new[] { "/api/past-nights/?search=no-such-name", "/api/past-nights/?page=1&pageSize=50" })
        {
            using var answer = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
            counts[path] = int.Parse(Commands().Match(string.Join(",", answer.Headers.GetValues("Server-Timing"))).Groups[1].Value, CultureInfo.InvariantCulture);
        }

        return counts;
    }

    protected static async Task<PersonId> PersonAsync(IServiceProvider sp) =>
        (await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Grow{Guid.NewGuid():N}"[..14], null, Channel.OpenLink, Ct)).Value!.Id;

    protected ClubApp App => _app;

    protected int Next() => _next++;

    public sealed class PastNights(ClubApp app, ITestOutputHelper output) : DatabaseCommandsDoNotGrowTests(app, output)
    {
        protected override async Task GrowAsync(IServiceProvider sp, PersonId organiser, int count)
        {
            var player = await PersonAsync(sp);
            for (var i = 0; i < count; i++)
            {
                var night = await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                    new PastNight(FirstPast.AddDays(7 * Next()), new TimeOnly(19, 0), new TimeOnly(22, 0), "Hall", 1, [organiser, player]), organiser, Ct);
                Assert.True(night.IsSuccess, night.Refusal?.Message);
                var tables = await sp.GetRequiredService<IRecordPastTables>().RecordAsync(
                    night.Value!.Id, [new PastTable(App.Offered[0], organiser, 2, 4, [organiser, player])], organiser, Ct);
                Assert.True(tables.IsSuccess, tables.Refusal?.Message);
            }
        }
    }

    public sealed class PeopleComing(ClubApp app, ITestOutputHelper output) : DatabaseCommandsDoNotGrowTests(app, output)
    {
        protected override async Task GrowAsync(IServiceProvider sp, PersonId organiser, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var r = await sp.GetRequiredService<IRegister>().RegisterAsync(App.Night, await PersonAsync(sp), null, Channel.OpenLink, Ct);
                Assert.True(r.IsSuccess, r.Refusal?.Message);
            }
        }
    }

    public sealed class Accounts(ClubApp app, ITestOutputHelper output) : DatabaseCommandsDoNotGrowTests(app, output)
    {
        protected override async Task GrowAsync(IServiceProvider sp, PersonId organiser, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var id = Guid.NewGuid().ToString("N");
                var r = await sp.GetRequiredService<ISignIn>().SignInAsync("growth-test", id, SignInEmail.Verified($"{id}@example.com"), $"Acc{id}"[..14], Ct);
                Assert.True(r.IsSuccess, r.Refusal?.Message);
            }
        }
    }

    public sealed class Series(ClubApp app, ITestOutputHelper output) : DatabaseCommandsDoNotGrowTests(app, output)
    {
        protected override async Task GrowAsync(IServiceProvider sp, PersonId organiser, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var first = Today.AddDays(40 + Next());
                var r = await sp.GetRequiredService<IScheduleNights>().CreateSeriesAsync(
                    new SeriesRequest($"Series {Next()}", first.DayOfWeek, 1, new TimeOnly(19, 0), new TimeOnly(22, 0), null, null, first, null, null), organiser, Ct);
                Assert.True(r.IsSuccess, r.Refusal?.Message);
            }
        }
    }

    public sealed class UpcomingNights(ClubApp app, ITestOutputHelper output) : DatabaseCommandsDoNotGrowTests(app, output)
    {
        protected override async Task GrowAsync(IServiceProvider sp, PersonId organiser, int count)
        {
            for (var i = 0; i < count; i++)
            {
                var r = await sp.GetRequiredService<IScheduleNights>().CreateOneOffAsync(
                    new OneOffNightRequest(Today.AddDays(40 + Next()), new TimeOnly(19, 0), null, "Growth", null, null), organiser, Ct);
                Assert.True(r.IsSuccess, r.Refusal?.Message);
            }
        }
    }
}

