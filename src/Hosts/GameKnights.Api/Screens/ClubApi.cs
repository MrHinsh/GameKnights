using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.LiveUpdates;
using GameKnights.SharedKernel;
using GameKnights.Api.Client;

namespace GameKnights.Api.Screens;

/// <summary>The web UI's API, served in process by the same screens as the HTTP endpoints.</summary>
public sealed class ClubApi(OpenLinkScreen openLink, SeatingScreen seating, HostCallScreen hostCall, MembersScreen members, DashboardScreen dashboard, ChannelsScreen channels, ClubLookScreen look, ILiveUpdates live) : IClubApi
{
    public Task<ApiResult<MembersView>> GetMembersAsync(CancellationToken ct = default) => members.GetAsync(ct);

    public Task<ApiResult<MembersView>> AddNameOnlyMemberAsync(string name, CancellationToken ct = default) => members.AddNameOnlyAsync(name, ct);

    public Task<ApiResult<MembersView>> MergeAsync(Guid nameOnlyId, Guid accountId, CancellationToken ct = default) =>
        members.MergeAsync(new PersonId(nameOnlyId), new PersonId(accountId), ct);

    public Task<ApiResult<MembersView>> ReplaceOpenLinkAsync(Guid gameNightId, CancellationToken ct = default) =>
        members.ReplaceOpenLinkAsync(new GameNightId(gameNightId), ct);

    public Task<ApiResult<MembersView>> CloseOpenLinkAsync(Guid gameNightId, CancellationToken ct = default) =>
        members.CloseOpenLinkAsync(new GameNightId(gameNightId), ct);

    public IDisposable WatchRankedCounts(Guid gameNightId, Action<IReadOnlyDictionary<Guid, int>> onChange) =>
        live.Watch<IReadOnlyList<LiveRankedCount>>(SelectionLiveTopics.RankedCountsFor(gameNightId), counts => onChange(counts.ToDictionary(c => c.GameId, c => c.Count)));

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

    public Task<ApiResult<SeatingView>> GetSeatingAsync(CancellationToken ct = default) => seating.GetCurrentAsync(ct);

    public Task<ApiResult<SeatingView>> ChooseGamesThatRunAsync(Guid gameNightId, CancellationToken ct = default) =>
        seating.ChooseGamesThatRunAsync(new GameNightId(gameNightId), ct);

    public Task<ApiResult<SeatingView>> SeatAsync(Guid gameNightId, Guid personId, int tableNo, CancellationToken ct = default) =>
        seating.SeatAsync(new GameNightId(gameNightId), new PersonId(personId), tableNo, ct);

    public Task<ApiResult<SeatingView>> UnseatAsync(Guid gameNightId, Guid personId, CancellationToken ct = default) =>
        seating.UnseatAsync(new GameNightId(gameNightId), new PersonId(personId), ct);

    public Task<ApiResult<PublishView>> PublishTablesAsync(Guid gameNightId, CancellationToken ct = default) =>
        seating.PublishAsync(new GameNightId(gameNightId), ct);

    public Task<ApiResult<PublicTablesView>> GetPublishedTablesAsync(string token, CancellationToken ct = default) =>
        seating.GetPublishedAsync(token, ct);

    public Task<ApiResult<HostCallView>> GetHostCallAsync(CancellationToken ct = default) => hostCall.GetAsync(ct);

    public Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string query, CancellationToken ct = default) =>
        hostCall.SearchAsync(query, ct);

    public Task<ApiResult<HostCallView>> NominateAsync(Guid gameNightId, int bggId, bool preferred, CancellationToken ct = default) =>
        hostCall.NominateAsync(new GameNightId(gameNightId), bggId, preferred, null, null, ct);

    public Task<ApiResult<HostCallView>> WithdrawNominationAsync(Guid gameNightId, Guid nominationId, CancellationToken ct = default) =>
        hostCall.WithdrawAsync(new GameNightId(gameNightId), nominationId, ct);

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(Guid gameNightId, Guid nominationId, CancellationToken ct = default) =>
        hostCall.MarkPreferredAsync(new GameNightId(gameNightId), nominationId, ct);

    public Task<ApiResult<HostCallView>> SetPlayersAsync(Guid gameNightId, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct = default) =>
        hostCall.SetPlayersAsync(new GameNightId(gameNightId), nominationId, minPlayers, maxPlayers, ct);

    public Task<ApiResult<HostCallView>> AddExpansionAsync(Guid gameNightId, Guid nominationId, int? bggId, string name, CancellationToken ct = default) =>
        hostCall.AddExpansionAsync(new GameNightId(gameNightId), nominationId, bggId, name, ct);

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(Guid gameNightId, Guid nominationId, string name, CancellationToken ct = default) =>
        hostCall.RemoveExpansionAsync(new GameNightId(gameNightId), nominationId, name, ct);
    public Task<ApiResult<DashboardView>> GetDashboardAsync(CancellationToken ct = default) => dashboard.GetAsync(ct);

    public Task<ClubLookView> GetClubLookAsync(CancellationToken ct = default) => look.GetAsync(ct);

    public Task<ApiResult<ClubLookView>> SetThemeAsync(string theme, CancellationToken ct = default) => look.SetThemeAsync(theme, ct);

    public Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetMyChannelsAsync(CancellationToken ct = default) => channels.GetAsync(ct);

    public Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetMyChannelAsync(string kind, bool on, CancellationToken ct = default) =>
        channels.SetAsync(kind, on, ct);
}
