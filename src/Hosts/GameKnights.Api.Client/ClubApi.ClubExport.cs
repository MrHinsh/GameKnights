using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>The club export (FR-053, T194; system admins only): the whole club's data as one JSON file.</summary>
public partial interface IClubApi
{
    /// <summary>What the export would hold, and the file name it is saved as.</summary>
    Task<ApiResult<ClubExportSummaryView>> GetClubExportSummaryAsync(CancellationToken ct = default);

    /// <summary>The whole club's data as one JSON file in the shape of contracts/club-import.md; recorded in the audit trail.</summary>
    Task<ApiResult<string>> ExportClubDataAsync(CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    /// <summary>Where a browser downloads the club export (the same operation as <see cref="ExportClubDataAsync"/>).</summary>
    public const string ClubExportPath = "/api/admin/export/club.json";

    public Task<ApiResult<ClubExportSummaryView>> GetClubExportSummaryAsync(CancellationToken ct = default) =>
        SendAsync<ClubExportSummaryView>(HttpMethod.Get, "api/admin/export", null, ct);

    public Task<ApiResult<string>> ExportClubDataAsync(CancellationToken ct = default) =>
        GetTextAsync(ClubExportPath.TrimStart('/'), ct);
}
