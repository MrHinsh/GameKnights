using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>Hosting from the night's page (T231, T232): nominating a BGG game, a club game or a game not on BGG, and changing a game not on BGG.</summary>
public partial interface IClubApi
{
    /// <summary>Through the club link: nominate a BGG game, a club game by id, or a new game not on BGG (FR-012d), as one of the host's games by number (FR-019): one in use is replaced; none takes the lowest free one.</summary>
    Task<ApiResult<HostCallView>> NominateAsync(string link, Guid nightId, Guid personId, GameChoiceInput game, bool preferred, int? number = null, bool includePoints = false, CancellationToken ct = default);

    /// <summary>Signed in: nominate a BGG game, a club game by id, or a new game not on BGG (FR-012d), as one of the host's games by number (FR-019): one in use is replaced; none takes the lowest free one.</summary>
    Task<ApiResult<HostCallView>> NominateAsync(Guid gameNightId, GameChoiceInput game, bool preferred, int? number = null, bool includePoints = false, CancellationToken ct = default);

    /// <summary>Through the club link: the host who added a game not on BGG changes it (FR-012d).</summary>
    Task<ApiResult<HostCallView>> EditGameAsync(string link, Guid nightId, Guid personId, Guid gameId, OwnGameInput game, bool includePoints = false, CancellationToken ct = default);

    /// <summary>Signed in: the host who added a game not on BGG changes it (FR-012d).</summary>
    Task<ApiResult<HostCallView>> EditGameAsync(Guid gameNightId, Guid gameId, OwnGameInput game, bool includePoints = false, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<HostCallView>> NominateAsync(string link, Guid nightId, Guid personId, GameChoiceInput game, bool preferred, int? number = null, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Post, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations",
            new { game.BggId, game.GameId, game.NotOnBgg, preferred, number }, includePoints, ct);

    public Task<ApiResult<HostCallView>> NominateAsync(Guid gameNightId, GameChoiceInput game, bool preferred, int? number = null, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Post, $"api/game-nights/{gameNightId}/nominations", new { game.BggId, game.GameId, game.NotOnBgg, preferred, number }, includePoints, ct);

    public Task<ApiResult<HostCallView>> EditGameAsync(string link, Guid nightId, Guid personId, Guid gameId, OwnGameInput game, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/games/{gameId}", game, includePoints, ct);

    public Task<ApiResult<HostCallView>> EditGameAsync(Guid gameNightId, Guid gameId, OwnGameInput game, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/game-nights/{gameNightId}/games/{gameId}", game, includePoints, ct);
}
