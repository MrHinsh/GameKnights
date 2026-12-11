using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameKnights.Host.Diagnostics;

/// <summary>
/// Why a page is slow to start (UX-0001): every response says, in a <c>Server-Timing</c> header, how long the
/// server took before it began answering, how much of that was database commands (and how many), and how much
/// was calls to the app's own API (and how many). Only durations and counts, never data, so it is safe on the
/// live site and shows in the browser's network panel.
/// </summary>
public static class ServerTiming
{
    private static readonly AsyncLocal<Tally?> Current = new();

    /// <summary>Counts every database command of the request it runs in.</summary>
    public static readonly DbCommandInterceptor Db = new DbTally();

    /// <summary>Times the request and writes the header as the response starts.</summary>
    public static IApplicationBuilder UseServerTiming(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        var tally = new Tally();
        Current.Value = tally;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["Server-Timing"] = tally.Header();
            return Task.CompletedTask;
        });
        return next(context);
    });

    /// <summary>Wraps the handler the screens use to call the app's own API, so those calls are counted too.</summary>
    public static HttpMessageHandler Counting(HttpMessageHandler inner) => new ApiTally(inner);

    /// <summary>One request's tally; adds are atomic because a render may run several loads at once.</summary>
    internal sealed class Tally
    {
        private readonly long started = Stopwatch.GetTimestamp();
        private long dbTicks;
        private int dbCount;
        private long apiTicks;
        private int apiCount;

        public void AddDb(TimeSpan d)
        {
            Interlocked.Add(ref dbTicks, d.Ticks);
            Interlocked.Increment(ref dbCount);
        }

        public void AddApi(TimeSpan d)
        {
            Interlocked.Add(ref apiTicks, d.Ticks);
            Interlocked.Increment(ref apiCount);
        }

        public string Header()
        {
            static string Ms(double ms) => ms.ToString("0.0", CultureInfo.InvariantCulture);
            var app = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            return $"app;dur={Ms(app)}, db;dur={Ms(TimeSpan.FromTicks(dbTicks).TotalMilliseconds)};desc=\"{dbCount} commands\", api;dur={Ms(TimeSpan.FromTicks(apiTicks).TotalMilliseconds)};desc=\"{apiCount} calls\"";
        }
    }

    private sealed class DbTally : DbCommandInterceptor
    {
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            Current.Value?.AddDb(eventData.Duration);
            return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
        }

        public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
        {
            Current.Value?.AddDb(eventData.Duration);
            return base.ReaderExecuted(command, eventData, result);
        }

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            Current.Value?.AddDb(eventData.Duration);
            return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
        {
            Current.Value?.AddDb(eventData.Duration);
            return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class ApiTally(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var tally = Current.Value;
            var start = Stopwatch.GetTimestamp();
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            finally
            {
                tally?.AddApi(Stopwatch.GetElapsedTime(start));
            }
        }
    }
}
