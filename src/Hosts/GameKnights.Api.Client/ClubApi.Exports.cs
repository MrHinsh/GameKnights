using GameKnights.Api.Client.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>The night on paper (FR-030, organisers only): the print view's data and the two CSV exports.</summary>
public partial interface IClubApi
{
    /// <summary>Everyone registered for the night with their picks, and the published tables.</summary>
    Task<ApiResult<NightSheetView>> GetNightSheetAsync(Guid nightId, CancellationToken ct = default);
    /// <summary>Registrations with votes as CSV text (the download is UTF-8 with a byte order mark).</summary>
    Task<ApiResult<string>> ExportRegistrationsCsvAsync(Guid nightId, CancellationToken ct = default);
    /// <summary>The published tables as CSV text, one row per player.</summary>
    Task<ApiResult<string>> ExportTablesCsvAsync(Guid nightId, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    /// <summary>Where a browser downloads a night's registrations CSV (the same operation as <see cref="ExportRegistrationsCsvAsync"/>).</summary>
    public static string RegistrationsCsvPath(Guid nightId) => $"/api/game-nights/{nightId}/exports/registrations.csv";

    /// <summary>Where a browser downloads a night's tables CSV (the same operation as <see cref="ExportTablesCsvAsync"/>).</summary>
    public static string TablesCsvPath(Guid nightId) => $"/api/game-nights/{nightId}/exports/tables.csv";

    public Task<ApiResult<NightSheetView>> GetNightSheetAsync(Guid nightId, CancellationToken ct = default) =>
        SendAsync<NightSheetView>(HttpMethod.Get, $"api/game-nights/{nightId}/exports", null, ct);

    public Task<ApiResult<string>> ExportRegistrationsCsvAsync(Guid nightId, CancellationToken ct = default) =>
        GetTextAsync(RegistrationsCsvPath(nightId).TrimStart('/'), ct);

    public Task<ApiResult<string>> ExportTablesCsvAsync(Guid nightId, CancellationToken ct = default) =>
        GetTextAsync(TablesCsvPath(nightId).TrimStart('/'), ct);

    /// <summary>A text answer (CSV), read with its byte order mark removed.</summary>
    private Task<ApiResult<string>> GetTextAsync(string path, CancellationToken ct) =>
        AnsweredAsync(() => RequestTextAsync(path, ct), ct);

    private async Task<ApiResult<string>> RequestTextAsync(string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        await identity.ApplyAsync(request, ct);
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var problem = await ReadProblemAsync(response, ct);
            return ApiResult<string>.Fail(problem.Code ?? $"http-{(int)response.StatusCode}", problem.Title ?? response.ReasonPhrase ?? "The request failed.");
        }

        var text = await response.Content.ReadAsStringAsync(ct);
        return ApiResult<string>.Success(text.TrimStart('﻿'));
    }
}
