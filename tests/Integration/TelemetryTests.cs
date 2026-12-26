using System.Diagnostics;
using System.Net.Http.Json;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace GameKnights.Tests.Integration;

/// <summary>
/// #56, FR-006, constitution IV: telemetry carries no names or email addresses. The host runs with its own
/// telemetry registration (ServiceDefaults: logs with formatted messages and scopes, ASP.NET Core and HttpClient
/// traces and metrics, runtime metrics); only an in-memory exporter is added beside it. Journeys run with a known
/// name and email, and neither may appear, as written, lower-cased or URL-encoded, in any log record (message,
/// attributes, scopes, exception), span (name, tags, events) or metric (name, tags). It cannot see what an exporter
/// or collector outside the host adds, nor journeys not run here.
/// </summary>
[Trait("Category", "Integration")]
[Collection(TelemetryCollection.Name)]
public class TelemetryTests(TelemetryTests.App app) : IClassFixture<TelemetryTests.App>
{
    private const string Name = "Quillon Ashgrove";
    private const string Email = "Quillon.Ashgrove@example.com";
    private const string NotificationsEmail = "Quillon.Mail@example.com";

    public sealed class App : ClubApp
    {
        public List<LogRecord> Logs { get; } = [];
        public List<Activity> Spans { get; } = [];
        public List<Metric> Metrics { get; } = [];

        protected override string LogLevel => "Information";

        protected override void ConfigureServices(IServiceCollection services)
        {
            services.Configure<OpenTelemetryLoggerOptions>(o => o.AddInMemoryExporter(Logs));
            services.AddOpenTelemetry()
                .WithTracing(t => t.AddInMemoryExporter(Spans))
                .WithMetrics(m => m.AddInMemoryExporter(Metrics));
        }

        public void Flush()
        {
            Services.GetService<TracerProvider>()?.ForceFlush();
            Services.GetService<MeterProvider>()?.ForceFlush();
            Services.GetService<LoggerProvider>()?.ForceFlush();
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task No_name_or_email_reaches_any_log_span_or_metric()
    {
        // A name-only member, put on the night through the club link.
        using (var link = app.Client())
        {
            var registered = await link.PostAsJsonAsync($"{app.NightPath}/registrations", new { name = Name }, Ct);
            Assert.True(registered.IsSuccessStatusCode, await registered.Content.ReadAsStringAsync(Ct));
        }

        await app.DeliverAsync();
        PersonId nameOnly;
        using (var scope = app.Services.CreateScope())
        {
            nameOnly = (await scope.ServiceProvider.GetRequiredService<IPeopleQueries>().GetNameOnlyMembersAsync(Ct)).Single(p => p.DisplayName == Name).Id;
        }

        // Sign-up with the known email and name, then claiming the name-only member.
        using var me = app.Client();
        var signUp = await me.PostAsync(new Uri("/dev/sign-in/new", UriKind.Relative),
            new FormUrlEncodedContent(new Dictionary<string, string> { ["email"] = Email, ["name"] = Name }), Ct);
        Assert.True((int)signUp.StatusCode is >= 200 and < 400, await signUp.Content.ReadAsStringAsync(Ct));
        await me.GetAsync(new Uri($"/join/{app.Link}", UriKind.Relative), Ct);
        var claim = await me.PostAsJsonAsync("/api/me/claim-name", new { personId = nameOnly.Value }, Ct);
        Assert.True(claim.IsSuccessStatusCode, await claim.Content.ReadAsStringAsync(Ct));

        await app.DeliverAsync();

        // Saving one's account under a shorter name (the claimed name stays reserved), and changing one's email.
        var account = await me.PutAsJsonAsync("/api/me/account", new { name = "Quillon A", bggUsername = (string?)null }, Ct);
        Assert.True(account.IsSuccessStatusCode, await account.Content.ReadAsStringAsync(Ct));
        var email = await me.PutAsJsonAsync("/api/me/notifications-email", new { email = NotificationsEmail }, Ct);
        Assert.True(email.IsSuccessStatusCode, await email.Content.ReadAsStringAsync(Ct));

        // A request that fails while reading the body: the name and email are in the malformed JSON.
        await app.DeliverAsync();
        app.Flush();
        var exceptionsBefore = app.Logs.Count(l => l.Exception is not null);
        var broken = await me.PutAsync(new Uri("/api/me/account", UriKind.Relative),
            new StringContent($"{{\"name\":\"{Name}\",\"email\":\"{Email}\",", System.Text.Encoding.UTF8, "application/json"), Ct);
        Assert.False(broken.IsSuccessStatusCode);

        await app.DeliverAsync();
        app.Flush();

        Assert.NotEmpty(app.Logs);
        Assert.NotEmpty(app.Spans);
        Assert.NotEmpty(app.Metrics);
        // The malformed request itself was logged with its exception, so the exception channel is searched.
        Assert.True(app.Logs.Count(l => l.Exception is not null) > exceptionsBefore, "the malformed request logged no exception");
        var leaks = Recorded().Where(r => Forms.Any(f => r.Text.Contains(f, StringComparison.Ordinal))).Select(r => r.Where).ToList();
        Assert.True(leaks.Count == 0, "Personal data in telemetry:\n" + string.Join("\n", leaks.Distinct()));
    }

    private static readonly string[] Forms =
        [.. new[] { Name, Email, NotificationsEmail, "Quillon", "Ashgrove" }.SelectMany(s => new[] { s, s.ToLowerInvariant(), Uri.EscapeDataString(s), Uri.EscapeDataString(s).Replace("%20", "+", StringComparison.Ordinal) }).Distinct()];

    private IEnumerable<(string Where, string Text)> Recorded()
    {
        foreach (var log in app.Logs.ToList())
        {
            var where = $"log {log.CategoryName}: {log.FormattedMessage ?? log.Body}";
            yield return (where, log.FormattedMessage ?? "");
            yield return (where, log.Body ?? "");
            foreach (var a in log.Attributes ?? [])
            {
                yield return (where + $" [{a.Key}]", $"{a.Key}={a.Value}");
            }

            var scopes = new List<string>();
            log.ForEachScope((scope, list) =>
            {
                foreach (var item in scope)
                {
                    list.Add($"{item.Key}={item.Value}");
                }

                list.Add(scope.Scope?.ToString() ?? "");
            }, scopes);
            foreach (var s in scopes)
            {
                yield return (where + " (scope)", s);
            }

            if (log.Exception is { } e)
            {
                yield return (where + " (exception)", e.ToString());
            }
        }

        foreach (var span in app.Spans.ToList())
        {
            var where = $"span {span.DisplayName}";
            yield return (where, span.DisplayName + " " + span.OperationName);
            foreach (var t in span.TagObjects)
            {
                yield return (where + $" [{t.Key}]", $"{t.Key}={t.Value}");
            }

            foreach (var e in span.Events)
            {
                yield return (where + $" event {e.Name}", e.Name + " " + string.Join(" ", e.Tags.Select(t => $"{t.Key}={t.Value}")));
            }
        }

        foreach (var metric in app.Metrics.ToList())
        {
            var where = $"metric {metric.Name}";
            yield return (where, metric.Name + " " + metric.Description);
            foreach (ref readonly var point in metric.GetMetricPoints())
            {
                var tags = new List<string>();
                foreach (var t in point.Tags)
                {
                    tags.Add($"{t.Key}={t.Value}");
                }

                yield return (where, string.Join(" ", tags));
            }
        }
    }
}

/// <summary>OpenTelemetry's listeners pick sources by name across the whole process, so this journey runs alone:
/// no other host's spans, logs or metrics reach its exporters, and its own reach no one else's.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TelemetryCollection
{
    public const string Name = "Telemetry, alone in the process";
}
