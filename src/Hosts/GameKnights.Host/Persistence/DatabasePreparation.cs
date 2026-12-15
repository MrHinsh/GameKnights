using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GameKnights.Host.Persistence;

/// <summary>
/// Readying the database (migrations, baselining, seeding) before the club can be used. On App Service it runs
/// just after the app starts answering, so the start-up probe is answered at once however long migrations take;
/// until it finishes, requests get a short "starting up" answer and the background workers wait.
/// </summary>
public sealed partial class DatabasePreparation
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Preparing the database (attempt {Attempt}).")]
    private static partial void LogPreparing(ILogger log, int attempt);

    [LoggerMessage(Level = LogLevel.Information, Message = "The database is ready after {Seconds:0.0}s; the club is open.")]
    private static partial void LogReady(ILogger log, double seconds);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Preparing the database failed (attempt {Attempt}); the site answers 'starting up' until it succeeds. Trying again in {Seconds}s.")]
    private static partial void LogFailed(ILogger log, Exception e, int attempt, double seconds);

    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes once the database is ready.</summary>
    public Task Ready => _ready.Task;

    public bool IsReady => _ready.Task.IsCompletedSuccessfully;

    /// <summary>Why the last attempt failed, while preparation is still not done.</summary>
    public string? LastFailure { get; private set; }

    /// <summary>Waits before another attempt after a failure: grows to a minute.</summary>
    public static TimeSpan RetryDelay(int attempt) => TimeSpan.FromSeconds(Math.Min(60, 5 * Math.Pow(2, attempt - 1)));

    /// <summary>Prepare now and wait for it (local runs, Aspire, tests): a failure stops the start, as it always has.</summary>
    public async Task RunAsync(Func<CancellationToken, Task> prepare, CancellationToken ct)
    {
        await prepare(ct);
        _ready.TrySetResult();
    }

    /// <summary>
    /// Prepare in the background (App Service). A failure is logged as critical and tried again after a growing
    /// delay, never silently: meanwhile requests say it is starting up and /health reports unhealthy.
    /// </summary>
    public Task StartInBackground(Func<CancellationToken, Task> prepare, ILogger log, CancellationToken stopping) =>
        Task.Run(async () =>
        {
            for (var attempt = 1; !stopping.IsCancellationRequested; attempt++)
            {
                try
                {
                    LogPreparing(log, attempt);
                    var started = System.Diagnostics.Stopwatch.StartNew();
                    await prepare(stopping);
                    LastFailure = null;
                    _ready.TrySetResult();
                    LogReady(log, started.Elapsed.TotalSeconds);
                    return;
                }
                catch (Exception) when (stopping.IsCancellationRequested)
                {
                    // Stopped while preparing: the app's services may already be disposed, so this is a stop, not a failure.
                    return;
                }
                catch (Exception e)
                {
                    LastFailure = e.Message;
                    var wait = RetryDelay(attempt);
                    LogFailed(log, e, attempt, wait.TotalSeconds);
                    try
                    {
                        await Task.Delay(wait, stopping);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            }
        }, CancellationToken.None);

    /// <summary>/health is unhealthy until the database is ready, so App Service sends no traffic to a start that has not finished.</summary>
    public HealthCheckResult Health() => IsReady
        ? HealthCheckResult.Healthy("The database is ready.")
        : HealthCheckResult.Unhealthy(LastFailure is null ? "Preparing the database." : $"Preparing the database failed: {LastFailure}");
}

/// <summary>Starts a background worker only once the database is ready, so no worker touches tables still being migrated.</summary>
public sealed class AfterPreparation(DatabasePreparation preparation, IHostedService worker) : IHostedService, IDisposable
{
    private readonly CancellationTokenSource _stopping = new();
    private Task _starting = Task.CompletedTask;
    private bool _started;
    private int _disposed;

    /// <summary>The worker this waits to start.</summary>
    public IHostedService Worker => worker;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (preparation.IsReady)
        {
            _started = true;
            return worker.StartAsync(cancellationToken);
        }

        var stopping = _stopping.Token;
        _starting = Task.Run(async () =>
        {
            try
            {
                await preparation.Ready.WaitAsync(stopping);
                _started = true;
                await worker.StartAsync(stopping);
            }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested)
            {
                // Stopped before the database was ready: the worker never ran.
            }
        }, CancellationToken.None);
        return Task.CompletedTask;
    }

    /// <summary>Cancels a start still waiting, then frees the token; a stop that comes after this finds nothing to cancel.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _stopping.Cancel();
        _stopping.Dispose();
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            await _stopping.CancelAsync();
        }

        await _starting;
        if (_started)
        {
            await worker.StopAsync(cancellationToken);
        }
    }
}

/// <summary>Answers "starting up" until the database is ready.</summary>
public static class StartingUp
{
    /// <summary>Seconds a client is asked to wait before trying again.</summary>
    public const int RetryAfterSeconds = 5;

    public static IApplicationBuilder UseStartingUp(this IApplicationBuilder app)
    {
        var preparation = app.ApplicationServices.GetRequiredService<DatabasePreparation>();
        return app.Use(async (context, next) =>
        {
            if (preparation.IsReady || Passes(context.Request.Path))
            {
                await next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers.RetryAfter = RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.Response.Headers.CacheControl = "no-store";
            if (IsMachine(context.Request.Path))
            {
                await Results.Problem(title: "Starting up", detail: "The club is getting ready. Try again in a few seconds.",
                    statusCode: StatusCodes.Status503ServiceUnavailable).ExecuteAsync(context);
                return;
            }

            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync(Page);
        });
    }

    /// <summary>Health, and the files the starting-up page itself uses, answer as usual.</summary>
    private static bool Passes(PathString path) =>
        path.StartsWithSegments("/health") || path.StartsWithSegments("/alive")
        || path.StartsWithSegments("/_content") || path.StartsWithSegments("/_framework")
        || Path.HasExtension(path.Value);

    /// <summary>The API, the MCP server and the live-update hub answer in JSON; the rest are screens.</summary>
    private static bool IsMachine(PathString path) =>
        path.StartsWithSegments("/api") || path.StartsWithSegments("/mcp") || path.StartsWithSegments("/hubs")
        || path.StartsWithSegments("/.well-known");

    // The theme's own roles (app.css); the page looks again on its own every few seconds.
    private const string Page = """
        <!DOCTYPE html>
        <html lang="en" data-theme="neutral">
        <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1.0" />
            <meta http-equiv="refresh" content="5" />
            <title>Starting up</title>
            <link rel="stylesheet" href="/_content/Web/app.css" />
        </head>
        <body>
            <main class="content" style="padding: 2rem 1rem; max-width: 40rem; margin: 0 auto;">
                <h1>Starting up</h1>
                <p>The club is getting ready. This page will open by itself in a few seconds.</p>
            </main>
        </body>
        </html>
        """;
}
