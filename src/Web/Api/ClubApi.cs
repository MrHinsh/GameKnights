namespace BoardGameClub.Web.Api;

/// <summary>
/// The web UI's only way into the app. Web references no module: App implements this over the
/// same screens the HTTP API uses, so pages and endpoints share one set of rules.
/// </summary>
public interface IClubApi
{
    Task<ApiResult<OpenLinkView>> GetOpenLinkAsync(string link, CancellationToken ct = default);
    /// <summary>Register a new name-only member (or re-register an existing one by name).</summary>
    Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, string name, CancellationToken ct = default);
    Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid personId, CancellationToken ct = default);
    Task<ApiResult<bool>> WithdrawAsync(string link, Guid personId, CancellationToken ct = default);
    Task<ApiResult<BallotView>> GetBallotAsync(string link, Guid personId, CancellationToken ct = default);
    Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid personId, BallotInput ballot, CancellationToken ct = default);
    /// <summary>Be told each game's ranked count (game id → count) whenever it changes. Dispose to stop.</summary>
    IDisposable WatchRankedCounts(Guid gameNightId, Action<IReadOnlyDictionary<Guid, int>> onChange);
}

public sealed record ApiResult<T>(T? Value, string? Code = null, string? Message = null)
{
    public bool Ok => Code is null;

    public static ApiResult<T> Success(T value) => new(value);

    public static ApiResult<T> Fail(string code, string message) => new(default, code, message);
}

public sealed record PersonView(Guid Id, string Name, bool HasAccount);

public sealed record GameView(
    Guid Id,
    int BggId,
    string Name,
    string? ImageUrl,
    int MinPlayers,
    int MaxPlayers,
    int? BestPlayers,
    int PlayingTimeMinutes,
    decimal Weight,
    decimal BggRating);

public sealed record OfferedGameView(GameView Game, IReadOnlyList<string> HostNames, int RankedCount, bool FitsTheNight);

public sealed record PhaseView(string Kind, DateTimeOffset OpensAt, DateTimeOffset ClosesAt, string State);

public sealed record OpenLinkView(
    Guid GameNightId,
    string ClubName,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    int Capacity,
    int Registered,
    bool LinkClosed,
    IReadOnlyList<PhaseView> Phases,
    IReadOnlyList<OfferedGameView> OfferedGames,
    IReadOnlyList<PersonView> KnownNames,
    IReadOnlyList<PersonView> RegisteredPeople,
    int MaxRanks)
{
    public bool VotingOpen => Phases.Any(p => p.Kind == "Voting" && p.State == "Open");
}

public sealed record BallotInput(IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No);

public sealed record BallotView(Guid PersonId, IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No, DateTimeOffset? UpdatedAt);
