using GameKnights.Api.Client.Screens;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Build tables beyond the draft: drafts to compare, the night's table settings and tables by hand (T134, T138, T145, T146).</summary>
public partial interface IClubApi
{
    /// <summary>Run a strategy and keep its draft to compare; the draft itself doesn't change.</summary>
    Task<ApiResult<SeatingView>> ProposeTablesAsync(Guid gameNightId, string strategy, int? gamesToRun = null, CancellationToken ct = default);
    /// <summary>Make a kept draft the draft.</summary>
    Task<ApiResult<SeatingView>> AdoptProposalAsync(Guid gameNightId, Guid proposalId, CancellationToken ct = default);
    /// <summary>How many games run this night; null lets the strategy propose a number.</summary>
    Task<ApiResult<SeatingView>> SetGamesToRunAsync(Guid gameNightId, int? count, CancellationToken ct = default);
    /// <summary>This night's points per rank; null returns to the club's.</summary>
    Task<ApiResult<SeatingView>> SetNightPointsAsync(Guid gameNightId, PointsPerRank? points, CancellationToken ct = default);
    /// <summary>Add a table for an offered game and its host.</summary>
    Task<ApiResult<SeatingView>> AddTableAsync(Guid gameNightId, Guid offerId, CancellationToken ct = default);
    /// <summary>Drop a table; its people go back to not seated.</summary>
    Task<ApiResult<SeatingView>> RemoveTableAsync(Guid gameNightId, int tableNo, CancellationToken ct = default);
    /// <summary>Change a table's game to another offered game; its players stay.</summary>
    Task<ApiResult<SeatingView>> SwapTableGameAsync(Guid gameNightId, int tableNo, Guid offerId, CancellationToken ct = default);
    /// <summary>Seat everyone not seated yet whose 1st choice is the table's game, until the table is full.</summary>
    Task<ApiResult<SeatingView>> SeatFirstChoicesAsync(Guid gameNightId, int tableNo, CancellationToken ct = default);
    /// <summary>The table analyses (Demand vs seats, Forecast tables) of the draft and each kept proposal (FR-041, T109).</summary>
    Task<ApiResult<TableAnalysesView>> GetTableAnalysesAsync(Guid gameNightId, CancellationToken ct = default);    /// <summary>Build tables for one night (the night switcher, T280).</summary>
    Task<ApiResult<SeatingView>> GetSeatingAsync(Guid gameNightId, CancellationToken ct = default);
    /// <summary>History: the night's builds, newest first (T280, M138).</summary>
    Task<ApiResult<IReadOnlyList<TablesBuildView>>> GetTablesBuildsAsync(Guid gameNightId, CancellationToken ct = default);
    /// <summary>Make an earlier build from History the draft (T280, M138).</summary>
    Task<ApiResult<SeatingView>> RestoreTablesBuildAsync(Guid gameNightId, Guid buildId, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<SeatingView>> ProposeTablesAsync(Guid gameNightId, string strategy, int? gamesToRun = null, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/seating/proposals", new { strategy, gamesToRun }, ct);

    public Task<ApiResult<SeatingView>> AdoptProposalAsync(Guid gameNightId, Guid proposalId, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/seating/proposals/{proposalId}/adopt", null, ct);

    public Task<ApiResult<SeatingView>> SetGamesToRunAsync(Guid gameNightId, int? count, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/seating/games-to-run", new { count }, ct);

    public Task<ApiResult<SeatingView>> SetNightPointsAsync(Guid gameNightId, PointsPerRank? points, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/seating/points",
            new { perRank = points is { } p ? new[] { p.First, p.Second, p.Third } : null, ok = points?.Ok }, ct);

    public Task<ApiResult<SeatingView>> AddTableAsync(Guid gameNightId, Guid offerId, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/seating/tables", new { offerId }, ct);

    public Task<ApiResult<SeatingView>> RemoveTableAsync(Guid gameNightId, int tableNo, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Delete, $"api/game-nights/{gameNightId}/seating/tables/{tableNo}", null, ct);

    public Task<ApiResult<SeatingView>> SwapTableGameAsync(Guid gameNightId, int tableNo, Guid offerId, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/seating/tables/{tableNo}/game", new { offerId }, ct);

    public Task<ApiResult<SeatingView>> SeatFirstChoicesAsync(Guid gameNightId, int tableNo, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/seating/tables/{tableNo}/first-choices", null, ct);

    public Task<ApiResult<TableAnalysesView>> GetTableAnalysesAsync(Guid gameNightId, CancellationToken ct = default) =>
        SendAsync<TableAnalysesView>(HttpMethod.Get, $"api/game-nights/{gameNightId}/seating/analyses", null, ct);
    public Task<ApiResult<SeatingView>> GetSeatingAsync(Guid gameNightId, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Get, $"api/game-nights/{gameNightId}/seating/draft", null, ct);

    public Task<ApiResult<IReadOnlyList<TablesBuildView>>> GetTablesBuildsAsync(Guid gameNightId, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<TablesBuildView>>(HttpMethod.Get, $"api/game-nights/{gameNightId}/seating/builds", null, ct);

    public Task<ApiResult<SeatingView>> RestoreTablesBuildAsync(Guid gameNightId, Guid buildId, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/seating/builds/{buildId}/restore", null, ct);
}
