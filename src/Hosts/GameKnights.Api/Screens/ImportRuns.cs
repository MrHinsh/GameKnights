using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GameKnights.Api.Screens;

/// <summary>
/// Runs club imports apart from the request that asked for one, so a dropped connection or a timeout
/// neither stops an import half way nor leaves the organiser without its result: the run goes on in its
/// own scope, and each organiser's last run (running, done or failed) can be read back afterwards.
/// Kept in memory: a restart forgets the last result, never the data already imported.
/// </summary>
public sealed partial class ImportRuns(IServiceScopeFactory scopes, IHostApplicationLifetime lifetime, TimeProvider clock, ILogger<ImportRuns> log)
{
    private sealed record Run(Task<ApiResult<ImportSummaryView>> Work, bool DryRun, DateTimeOffset StartedAt, string File);

    private readonly ConcurrentDictionary<PersonId, Run> _last = new();
    private readonly Lock _gate = new();

    /// <summary>
    /// Starts a run. Asked again for the same one while it is still going, hands that back; asked for another (a different
    /// file, or the import while its preview still runs), starts it once that has ended, so each caller gets its own result.
    /// </summary>
    public Task<ApiResult<ImportSummaryView>> Start(PersonId organiser, ClubImport.ClubFile? file, bool dryRun)
    {
        lock (_gate)
        {
            // Only its fingerprint is kept with the run, never the file itself.
            var asked = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(file)));
            var going = _last.TryGetValue(organiser, out var last) && !last.Work.IsCompleted ? last : null;
            if (going is not null && going.DryRun == dryRun && going.File == asked)
            {
                return going.Work;
            }

            var run = new Run(Task.Run(async () =>
            {
                if (going is not null)
                {
                    await going.Work;
                }

                return await RunAsync(organiser, file, dryRun);
            }), dryRun, clock.GetUtcNow(), asked);
            _last[organiser] = run;
            return run.Work;
        }
    }

    /// <summary>The organiser's last run, or null when they have not run one since the app started.</summary>
    public ImportRunView? Last(PersonId organiser)
    {
        if (!_last.TryGetValue(organiser, out var run))
        {
            return null;
        }

        if (!run.Work.IsCompleted)
        {
            return new ImportRunView("running", run.DryRun, run.StartedAt, null, null);
        }

        var result = run.Work.Result;
        return result.Ok
            ? new ImportRunView("done", run.DryRun, run.StartedAt, result.Value, null)
            : new ImportRunView("failed", run.DryRun, run.StartedAt, null, result.Message);
    }

    private async Task<ApiResult<ImportSummaryView>> RunAsync(PersonId organiser, ClubImport.ClubFile? file, bool dryRun)
    {
        var kind = dryRun ? "Import preview" : "Import";
        Started(log, kind, organiser.Value, file?.Members?.Length ?? 0, file?.Games?.Length ?? 0, file?.History?.Length ?? 0);
        var started = clock.GetTimestamp();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<ClubImport>()
                .ImportAsync(organiser, file, dryRun, lifetime.ApplicationStopping);
            if (result.Ok)
            {
                var seconds = clock.GetElapsedTime(started).TotalSeconds;
                var counts = string.Join(", ", result.Value!.Counts.Select(c => $"{c.Kind} +{c.Added} ({c.Skipped} already here)"));
                Finished(log, kind, seconds, counts, result.Value.Warnings.Count);
            }
            else
            {
                var seconds = clock.GetElapsedTime(started).TotalSeconds;
                Refused(log, kind, seconds, result.Code, result.Message);
            }

            return result;
        }
        catch (Exception e)
        {
            var seconds = clock.GetElapsedTime(started).TotalSeconds;
            Failed(log, e, kind, seconds);
            return ApiResult<ImportSummaryView>.Fail("import-failed",
                "The import stopped part way: " + e.Message + " Importing the same file again adds only what is still missing.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Kind} started by {Organiser}: {Members} members, {Games} games, {Nights} past nights")]
    private static partial void Started(ILogger log, string kind, Guid organiser, int members, int games, int nights);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Kind} finished in {Seconds:0.0}s: {Counts}; {Warnings} warnings")]
    private static partial void Finished(ILogger log, string kind, double seconds, string counts, int warnings);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Kind} refused after {Seconds:0.0}s: {Code} {Reason}")]
    private static partial void Refused(ILogger log, string kind, double seconds, string? code, string? reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Kind} failed after {Seconds:0.0}s")]
    private static partial void Failed(ILogger log, Exception e, string kind, double seconds);
}