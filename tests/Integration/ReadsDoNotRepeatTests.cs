using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using GameKnights.SharedKernel.Data;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Integration;

/// <summary>#45: one API request asks the database the same question once. Every GET is asked as an organiser, a member and a visitor.</summary>
public sealed partial class ReadsDoNotRepeatTests(ClubApp app, ITestOutputHelper output) : IClassFixture<ClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    /// <summary>Every command this app's database is sent, with its values.</summary>
    private sealed class Commands(string file) : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly ConcurrentBag<IDisposable> _listening = [];

        public ConcurrentQueue<string> Sent { get; } = [];

        public void OnNext(DiagnosticListener value)
        {
            if (value.Name == DbLoggerCategory.Name)
            {
                _listening.Add(value.Subscribe(this));
            }
        }

        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Key == RelationalEventId.CommandExecuting.Name && value.Value is CommandEventData { Command: { } command } && command.Connection?.DataSource == file)
            {
                Sent.Enqueue(Space().Replace(command.CommandText, " ") + " -- "
                    + string.Join(", ", command.Parameters.Cast<DbParameter>().Select(p => Convert.ToString(p.Value, CultureInfo.InvariantCulture))));
            }
        }

        public void OnCompleted() { }
        public void OnError(Exception error) { }

        public void Dispose()
        {
            foreach (var l in _listening)
            {
                l.Dispose();
            }
        }
    }

    [Fact]
    public async Task No_read_asks_the_database_the_same_question_twice()
    {
        string file;
        using (var scope = app.Services.CreateScope())
        {
            file = scope.ServiceProvider.GetServices<GameKnights.GameNights.Data.GameNightsDbContext>().First().Database.GetDbConnection().DataSource;
        }

        using var commands = new Commands(file);
        using var all = DiagnosticListener.AllListeners.Subscribe(commands);
        var repeats = new List<string>();
        var reads = 0;
        foreach (var who in new[] { "Alex Organiser", "Dana Player", null })
        {
            using var client = who is null ? app.Client() : await app.SignedInAsync(who);
            foreach (var pattern in app.Services.GetServices<EndpointDataSource>().SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
                .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
                .Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/')).Where(p => p.StartsWith("/api/", StringComparison.Ordinal)).Distinct()
                .Append("/api/audit?search=e")) // A search names what it looks through, then the rows it found.
            {
                var path = pattern.Replace("{link}", Uri.EscapeDataString(app.Link)).Replace("{date}", "2026-01-05")
                    .Replace("{personId:guid}", app.Accounts["Dana Player"].Value.ToString());
                path = Regex.Replace(path, @"\{(nightId|id):guid\}", app.Night.Value.ToString());
                if (path.Contains('{') || path.Contains("/search"))
                {
                    continue;
                }

                (await client.GetAsync(new Uri(path, UriKind.Relative), Ct)).Dispose(); // The first call may do once-only work.
                commands.Sent.Clear();
                using var answer = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
                reads += answer.IsSuccessStatusCode && !commands.Sent.IsEmpty ? 1 : 0;
                repeats.AddRange(commands.Sent.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => $"{who ?? "Visitor"} {pattern}: {g.Count()} times {g.Key}"));
            }
        }

        foreach (var r in repeats)
        {
            output.WriteLine(r);
        }

        Assert.True(reads > 40, $"Only {reads} reads were seen to reach the database.");
        Assert.True(repeats.Count == 0, $"{repeats.Count} questions were asked more than once:\n" + string.Join("\n", repeats));
    }
}
