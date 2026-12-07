using BoardGameClub.Infrastructure.SignalR;
using BoardGameClub.Web.Api;

namespace BoardGameClub.App.Screens;

/// <summary>The web UI's API, served in process by the same screens as the HTTP endpoints.</summary>
public sealed class ClubApi(OpenLinkScreen openLink, RankedCountsFeed rankedCounts) : IClubApi
{
    public IDisposable WatchRankedCounts(Guid gameNightId, Action<IReadOnlyDictionary<Guid, int>> onChange) =>
        rankedCounts.Watch(gameNightId, onChange);

    public Task<ApiResult<OpenLinkView>> GetOpenLinkAsync(string link, CancellationToken ct = default) => openLink.GetAsync(link, ct);

    public Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, string name, CancellationToken ct = default) =>
        openLink.RegisterNewNameAsync(link, name, ct);

    public Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid personId, CancellationToken ct = default) =>
        openLink.RegisterExistingAsync(link, personId, ct);

    public Task<ApiResult<bool>> WithdrawAsync(string link, Guid personId, CancellationToken ct = default) =>
        openLink.WithdrawAsync(link, personId, ct);

    public Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid personId, CancellationToken ct = default) =>
        openLink.GetBallotAsync(link, personId, ct);

    public Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid personId, BallotInput ballot, CancellationToken ct = default) =>
        openLink.SaveBallotAsync(link, personId, ballot, ct);
}
