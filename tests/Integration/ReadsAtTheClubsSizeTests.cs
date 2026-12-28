using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Library.Data;
using GameKnights.Library.Domain;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #45: the reads that were slowest on a club of real size, on made-up data as large: 104 past nights of four tables each, and
/// 1,900 games in five members' collections. Each takes at most so many database commands. The times are written out, not held
/// to a limit: they depend on the computer.
/// </summary>
public sealed partial class ReadsAtTheClubsSizeTests(ClubApp app, ITestOutputHelper output) : IClassFixture<ClubApp>
{
    private const int Nights = 104, Tables = 4, Seats = 4, Games = 1900;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [GeneratedRegex(@"desc=""(\d+) commands""")]
    private static partial Regex Commands();

    [Fact]
    public async Task Past_nights_Home_and_the_Collection_take_few_database_commands_at_the_clubs_size()
    {
        using (var scope = app.Services.CreateScope())
        {
            await SeedNightsAsync(scope.ServiceProvider);
            await SeedCollectionAsync(scope.ServiceProvider);
        }

        await app.DeliverAsync();
        using var client = await app.SignedInAsync("Alex Organiser");

        var past = await client.GetFromJsonAsync<PastPage>("/api/past-nights/?page=1&pageSize=50", Ct);
        Assert.Equal((50, Nights), (past!.Nights.Count, past.Total));
        Assert.Equal(Games, (await client.GetFromJsonAsync<Count>("/api/collection/count", Ct))!.Matching);
        Assert.InRange((await client.GetFromJsonAsync<Count>("/api/collection/count?complexity=Light", Ct))!.Matching, 1, Games - 1);

        var over = new List<string>();
        foreach (var (path, most) in new[]
        {
            ("/api/past-nights/?page=1&pageSize=50", 9),
            ("/api/home", 24),
            ("/api/collection?page=1", 7),
            ("/api/collection?page=1&complexity=Light", 8),
            ("/api/collection/count?complexity=Light", 3),
        })
        {
            var times = new List<double>();
            var took = 0;
            for (var i = 0; i < 5; i++)
            {
                var watch = Stopwatch.StartNew();
                using var answer = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
                await answer.Content.ReadAsByteArrayAsync(Ct);
                times.Add(watch.Elapsed.TotalMilliseconds);
                answer.EnsureSuccessStatusCode();
                took = int.Parse(Commands().Match(string.Join(",", answer.Headers.GetValues("Server-Timing"))).Groups[1].Value, CultureInfo.InvariantCulture);
            }

            times.Sort();
            output.WriteLine($"{took,4} commands, at most {most,3}; {times[2],6:0} ms, slowest {times[^1],6:0} ms  {path}");
            if (took > most)
            {
                over.Add($"{path} took {took}, at most {most}");
            }
        }

        Assert.True(over.Count == 0, "These reads take more database commands than they may:\n" + string.Join("\n", over));
    }

    private sealed record PastPage(IReadOnlyList<object> Nights, int Total);

    private sealed record Count(int Matching);

    private async Task SeedNightsAsync(IServiceProvider sp)
    {
        var organiser = app.Accounts["Alex Organiser"];
        var people = new List<PersonId>();
        for (var i = 0; i < 40; i++)
        {
            people.Add(Ok(await sp.GetRequiredService<IAddNameOnlyMember>().AddAsync($"Player {i:D2}", null, Channel.OpenLink, Ct)).Id);
        }

        var first = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7 * Nights);
        for (var n = 0; n < Nights; n++)
        {
            var coming = Enumerable.Range(0, Tables * Seats).Select(i => people[(n * 3 + i) % people.Count]).ToList();
            var night = Ok(await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                new PastNight(first.AddDays(7 * n), new TimeOnly(19, 0), new TimeOnly(22, 0), "Hall", Tables, coming), organiser, Ct));
            var tables = coming.Chunk(Seats).Select((seated, t) => new PastTable(app.Offered[(n + t) % app.Offered.Count], seated[0], 2, 6, seated)).ToList();
            Ok(await sp.GetRequiredService<IRecordPastTables>().RecordAsync(night.Id, tables, organiser, Ct));
        }
    }

    private async Task SeedCollectionAsync(IServiceProvider sp)
    {
        var now = DateTimeOffset.UtcNow;
        var db = sp.GetRequiredService<GamesDbContext>();
        db.MemberCollections.RemoveRange(db.MemberCollections);
        db.Games.RemoveRange(db.Games.Where(g => g.BggId == null));
        await db.SaveChangesAsync(Ct);
        foreach (var (owner, o) in app.Accounts.Values.Take(5).Select((p, o) => (p, o)))
        {
            // Each owns every fifth game, and a few that others own too.
            var collection = MemberCollection.Start(owner, $"size{o}", now);
            collection.Merge([.. Enumerable.Range(0, Games).Where(i => i % 5 == o || i % 40 == o).Select(i => new CollectionItem(900_000 + i, $"Size game {i:D4}", true, i % 7 == 0))], now);
            db.MemberCollections.Add(collection);
        }

        db.Games.AddRange(Enumerable.Range(0, Games).Select(i => Game.FromReference(
            new GameReferenceData(900_000 + i, $"Size game {i:D4}", null, 2, 5, 4, 60, 1.0m + i % 40 / 10m, 6.5m, Mechanisms: [$"Mechanism {i % 60}", $"Mechanism {i % 7}"]), now)));
        await db.SaveChangesAsync(Ct);
    }

    private static T Ok<T>(Result<T> r) => r.IsSuccess ? r.Value! : throw new InvalidOperationException(r.Refusal!.Message);
}
