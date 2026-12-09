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
    /// </summary>
    Task<ApiResult<ImportSummaryView>> ImportClubDataAsync(string fileJson, bool dryRun, bool applyClubSettings, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<ImportSummaryView>> ImportClubDataAsync(string fileJson, bool dryRun, bool applyClubSettings, CancellationToken ct = default)
    {
        JsonElement body;
        try
        {
            using var doc = JsonDocument.Parse(fileJson);
            body = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Task.FromResult(ApiResult<ImportSummaryView>.Fail("file-invalid", "That file is not JSON. Choose a club data file."));
        }

        return SendAsync<ImportSummaryView>(HttpMethod.Post,
            $"api/import?dryRun={(dryRun ? "true" : "false")}&applyClubSettings={(applyClubSettings ? "true" : "false")}", body, ct);
    }
}
