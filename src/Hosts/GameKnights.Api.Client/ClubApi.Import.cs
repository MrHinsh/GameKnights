using System.Text.Json;
using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>The club import (contracts/club-import.md, organisers only).</summary>
public partial interface IClubApi
{
    /// <summary>
    /// Bring a club data file into the club, adding only what is missing: never changes accounts, roles,
    /// the club link or anything already there. A dry run returns the same summary and changes nothing.
    /// The import carries on to the end even if this call is cut off; its result is then read back.
    /// </summary>
    Task<ApiResult<ImportSummaryView>> ImportClubDataAsync(string fileJson, bool dryRun, bool applyClubSettings, CancellationToken ct = default);

    /// <summary>The organiser's last import since the site started: running, done with its summary, or failed with why.</summary>
    Task<ApiResult<ImportRunView>> GetLastImportAsync(CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    private static readonly TimeSpan ImportPoll = TimeSpan.FromSeconds(2);

    public async Task<ApiResult<ImportSummaryView>> ImportClubDataAsync(string fileJson, bool dryRun, bool applyClubSettings, CancellationToken ct = default)
    {
        JsonElement body;
        try
        {
            using var doc = JsonDocument.Parse(fileJson);
            body = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return ApiResult<ImportSummaryView>.Fail("file-invalid", "That file is not JSON. Choose a club data file.");
        }

        try
        {
            return await SendAsync<ImportSummaryView>(HttpMethod.Post,
                $"api/import?dryRun={(dryRun ? "true" : "false")}&applyClubSettings={(applyClubSettings ? "true" : "false")}", body, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is TaskCanceledException or HttpRequestException)
        {
            // A long import outlasts the request (timeout or dropped connection), but the run goes on: wait for it.
            return await AwaitImportAsync(ct);
        }
    }

    public Task<ApiResult<ImportRunView>> GetLastImportAsync(CancellationToken ct = default) =>
        SendAsync<ImportRunView>(HttpMethod.Get, "api/import/last", null, ct);

    private async Task<ApiResult<ImportSummaryView>> AwaitImportAsync(CancellationToken ct)
    {
        while (true)
        {
            await Task.Delay(ImportPoll, ct);
            ApiResult<ImportRunView> last;
            try
            {
                last = await GetLastImportAsync(ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested && e is TaskCanceledException or HttpRequestException)
            {
                continue;
            }

            if (!last.Ok)
            {
                return ApiResult<ImportSummaryView>.Fail(last.Code!, last.Message!);
            }

            switch (last.Value!.State)
            {
                case "done":
                    return ApiResult<ImportSummaryView>.Success(last.Value.Summary!);
                case "failed":
                    return ApiResult<ImportSummaryView>.Fail("import-failed", last.Value.Error!);
            }
        }
    }
}
