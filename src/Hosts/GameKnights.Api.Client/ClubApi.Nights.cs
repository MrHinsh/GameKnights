using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Scheduling (organisers only): series, one-off nights, night control and the club's defaults.</summary>
public partial interface IClubApi
{
    Task<ApiResult<IReadOnlyList<GameNightSeriesDto>>> GetSeriesAsync(CancellationToken ct = default);
    /// <summary>The series searched (name or venue), filtered (all, running or ended) and paged: 25 or 50, a page past the end the last (FR-101-6).</summary>
    Task<ApiResult<PagedResult<GameNightSeriesDto>>> GetSeriesPageAsync(string? search, string? filter, int? page, int? pageSize, CancellationToken ct = default);
    Task<ApiResult<GameNightSeriesDto>> CreateSeriesAsync(SeriesRequest series, CancellationToken ct = default);
    Task<ApiResult<GameNightSeriesDto>> EditSeriesAsync(Guid seriesId, SeriesRequest series, CancellationToken ct = default);
    Task<ApiResult<GameNightSeriesDto>> EndSeriesAsync(Guid seriesId, CancellationToken ct = default);
    Task<ApiResult<GameNightSeriesDto>> SkipDateAsync(Guid seriesId, DateOnly date, string? reason = null, CancellationToken ct = default);
    Task<ApiResult<GameNightSeriesDto>> UnskipDateAsync(Guid seriesId, DateOnly date, CancellationToken ct = default);
    Task<ApiResult<GameNightDto>> CreateOneOffNightAsync(OneOffNightRequest night, CancellationToken ct = default);
    Task<ApiResult<GameNightDto>> CancelNightAsync(Guid nightId, CancellationToken ct = default);
    Task<ApiResult<GameNightDto>> MoveNightAsync(Guid nightId, DateOnly to, CancellationToken ct = default);
    /// <summary>Change an open night's venue, closing time, attendee limit or table limit (M50).</summary>
    Task<ApiResult<GameNightDto>> ChangeNightAsync(Guid nightId, NightChange change, CancellationToken ct = default);

    /// <summary>Any member: the current night's id and date, for whatever works on the current night.</summary>
    Task<ApiResult<CurrentNightView>> GetCurrentNightAsync(CancellationToken ct = default);
    /// <summary>The upcoming nights and, for one (the next when null), its phases.</summary>
    Task<ApiResult<NightControlView>> GetNightControlAsync(Guid? nightId = null, CancellationToken ct = default);
    /// <summary>Close a phase now (HostCall, Voting or Registration); the next phase opens.</summary>
    Task<ApiResult<NightControlView>> ClosePhaseAsync(Guid nightId, string kind, CancellationToken ct = default);
    /// <summary>Open a phase that hasn't opened yet, now.</summary>
    Task<ApiResult<NightControlView>> OpenPhaseAsync(Guid nightId, string kind, CancellationToken ct = default);
    /// <summary>Reopen a closed phase until a time, or until closed by hand (null).</summary>
    Task<ApiResult<NightControlView>> ReopenPhaseAsync(Guid nightId, string kind, DateTimeOffset? until, CancellationToken ct = default);
    /// <summary>Give an open phase a new close time, or (null) leave it open until closed by hand.</summary>
    Task<ApiResult<NightControlView>> ExtendPhaseAsync(Guid nightId, string kind, DateTimeOffset? until, CancellationToken ct = default);

    Task<ApiResult<ClubDefaultsView>> GetClubDefaultsAsync(CancellationToken ct = default);
    Task<ApiResult<ClubDefaultsView>> SaveClubDefaultsAsync(ClubDefaultsView defaults, CancellationToken ct = default);
    /// <summary>Every stage strategy by name, its settings and whether it is built (M49).</summary>
    Task<ApiResult<IReadOnlyList<GameKnights.Selection.Contracts.SelectionStrategyView>>> ListStrategiesAsync(CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<IReadOnlyList<GameNightSeriesDto>>> GetSeriesAsync(CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<GameNightSeriesDto>>(HttpMethod.Get, "api/series", null, ct);

    public Task<ApiResult<PagedResult<GameNightSeriesDto>>> GetSeriesPageAsync(string? search, string? filter, int? page, int? pageSize, CancellationToken ct = default) =>
        SendAsync<PagedResult<GameNightSeriesDto>>(HttpMethod.Get, "api/series" + Paging.Query(search, filter ?? "all", page, pageSize), null, ct);

    public Task<ApiResult<GameNightSeriesDto>> CreateSeriesAsync(SeriesRequest series, CancellationToken ct = default) =>
        SendAsync<GameNightSeriesDto>(HttpMethod.Post, "api/series", series, ct);

    public Task<ApiResult<GameNightSeriesDto>> EditSeriesAsync(Guid seriesId, SeriesRequest series, CancellationToken ct = default) =>
        SendAsync<GameNightSeriesDto>(HttpMethod.Put, $"api/series/{seriesId}", series, ct);

    public Task<ApiResult<GameNightSeriesDto>> EndSeriesAsync(Guid seriesId, CancellationToken ct = default) =>
        SendAsync<GameNightSeriesDto>(HttpMethod.Post, $"api/series/{seriesId}/end", null, ct);

    public Task<ApiResult<GameNightSeriesDto>> SkipDateAsync(Guid seriesId, DateOnly date, string? reason = null, CancellationToken ct = default) =>
        SendAsync<GameNightSeriesDto>(HttpMethod.Post, $"api/series/{seriesId}/skipped", new { date, reason }, ct);

    public Task<ApiResult<GameNightSeriesDto>> UnskipDateAsync(Guid seriesId, DateOnly date, CancellationToken ct = default) =>
        SendAsync<GameNightSeriesDto>(HttpMethod.Delete, $"api/series/{seriesId}/skipped/{date:yyyy-MM-dd}", null, ct);

    public Task<ApiResult<GameNightDto>> CreateOneOffNightAsync(OneOffNightRequest night, CancellationToken ct = default) =>
        SendAsync<GameNightDto>(HttpMethod.Post, "api/game-nights", night, ct);

    public Task<ApiResult<GameNightDto>> CancelNightAsync(Guid nightId, CancellationToken ct = default) =>
        SendAsync<GameNightDto>(HttpMethod.Post, $"api/game-nights/{nightId}/cancel", null, ct);

    public Task<ApiResult<GameNightDto>> MoveNightAsync(Guid nightId, DateOnly to, CancellationToken ct = default) =>
        SendAsync<GameNightDto>(HttpMethod.Post, $"api/game-nights/{nightId}/move", new { date = to }, ct);

    public Task<ApiResult<GameNightDto>> ChangeNightAsync(Guid nightId, NightChange change, CancellationToken ct = default) =>
        SendAsync<GameNightDto>(HttpMethod.Put, $"api/game-nights/{nightId}/settings", change, ct);

    public Task<ApiResult<CurrentNightView>> GetCurrentNightAsync(CancellationToken ct = default) =>
        SendAsync<CurrentNightView>(HttpMethod.Get, "api/game-nights/current", null, ct);

    public Task<ApiResult<NightControlView>> GetNightControlAsync(Guid? nightId = null, CancellationToken ct = default) =>
        SendAsync<NightControlView>(HttpMethod.Get, nightId is { } id ? $"api/night-control?night={id}" : "api/night-control", null, ct);

    public Task<ApiResult<NightControlView>> ClosePhaseAsync(Guid nightId, string kind, CancellationToken ct = default) =>
        SendAsync<NightControlView>(HttpMethod.Post, $"api/game-nights/{nightId}/phases/{Uri.EscapeDataString(kind)}/close", new { until = (DateTimeOffset?)null }, ct);

    public Task<ApiResult<NightControlView>> OpenPhaseAsync(Guid nightId, string kind, CancellationToken ct = default) =>
        SendAsync<NightControlView>(HttpMethod.Post, $"api/game-nights/{nightId}/phases/{Uri.EscapeDataString(kind)}/open", new { until = (DateTimeOffset?)null }, ct);

    public Task<ApiResult<NightControlView>> ReopenPhaseAsync(Guid nightId, string kind, DateTimeOffset? until, CancellationToken ct = default) =>
        SendAsync<NightControlView>(HttpMethod.Post, $"api/game-nights/{nightId}/phases/{Uri.EscapeDataString(kind)}/reopen", new { until }, ct);

    public Task<ApiResult<NightControlView>> ExtendPhaseAsync(Guid nightId, string kind, DateTimeOffset? until, CancellationToken ct = default) =>
        SendAsync<NightControlView>(HttpMethod.Post, $"api/game-nights/{nightId}/phases/{Uri.EscapeDataString(kind)}/extend", new { until }, ct);

    public Task<ApiResult<ClubDefaultsView>> GetClubDefaultsAsync(CancellationToken ct = default) =>
        SendAsync<ClubDefaultsView>(HttpMethod.Get, "api/club/defaults", null, ct);

    public Task<ApiResult<ClubDefaultsView>> SaveClubDefaultsAsync(ClubDefaultsView defaults, CancellationToken ct = default) =>
        SendAsync<ClubDefaultsView>(HttpMethod.Put, "api/club/defaults", defaults, ct);

    public Task<ApiResult<IReadOnlyList<GameKnights.Selection.Contracts.SelectionStrategyView>>> ListStrategiesAsync(CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<GameKnights.Selection.Contracts.SelectionStrategyView>>(HttpMethod.Get, "api/selection/strategies", null, ct);
}
