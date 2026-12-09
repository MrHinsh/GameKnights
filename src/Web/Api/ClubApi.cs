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

    // Organiser seating (signed-in organisers only).

    /// <summary>Scores, games that run, draft tables and the unseated list for the current game night.</summary>
    Task<ApiResult<SeatingView>> GetSeatingAsync(CancellationToken ct = default);
    /// <summary>Score the votes and decide the games that run; the draft gets one table per game.</summary>
    Task<ApiResult<SeatingView>> ChooseGamesThatRunAsync(Guid gameNightId, CancellationToken ct = default);
    Task<ApiResult<SeatingView>> SeatAsync(Guid gameNightId, Guid personId, int tableNo, CancellationToken ct = default);
    Task<ApiResult<SeatingView>> UnseatAsync(Guid gameNightId, Guid personId, CancellationToken ct = default);
    Task<ApiResult<PublishView>> PublishTablesAsync(Guid gameNightId, CancellationToken ct = default);

    // Host call (signed-in members).

    /// <summary>The current night's host call and the signed-in member's own nominations.</summary>
    Task<ApiResult<HostCallView>> GetHostCallAsync(CancellationToken ct = default);
    /// <summary>Search cached games, then BGG, by name or a pasted BGG link.</summary>
    Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string query, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> NominateAsync(Guid gameNightId, int bggId, bool preferred, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> WithdrawNominationAsync(Guid gameNightId, Guid nominationId, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> MarkPreferredAsync(Guid gameNightId, Guid nominationId, CancellationToken ct = default);
    /// <summary>Set the players a nomination runs for (FR-037).</summary>
    Task<ApiResult<HostCallView>> SetPlayersAsync(Guid gameNightId, Guid nominationId, int minPlayers, int maxPlayers, CancellationToken ct = default);
    /// <summary>Add an expansion: one from BGG's list (bggId) or free text (bggId null).</summary>
    Task<ApiResult<HostCallView>> AddExpansionAsync(Guid gameNightId, Guid nominationId, int? bggId, string name, CancellationToken ct = default);
    Task<ApiResult<HostCallView>> RemoveExpansionAsync(Guid gameNightId, Guid nominationId, string name, CancellationToken ct = default);

    // Members (signed-in organisers only).

    /// <summary>Invite link, the current night's open link, members and name-only members.</summary>
    Task<ApiResult<MembersView>> GetMembersAsync(CancellationToken ct = default);
    Task<ApiResult<MembersView>> AddNameOnlyMemberAsync(string name, CancellationToken ct = default);
    /// <summary>Merge a name-only member into an account; their registrations and votes move to it.</summary>
    Task<ApiResult<MembersView>> MergeAsync(Guid nameOnlyId, Guid accountId, CancellationToken ct = default);
    /// <summary>Replace the open link: the old one stops working at once.</summary>
    Task<ApiResult<MembersView>> ReplaceOpenLinkAsync(Guid gameNightId, CancellationToken ct = default);
    /// <summary>Close the open link: it still shows the night, but only signed-in members can make changes.</summary>
    Task<ApiResult<MembersView>> CloseOpenLinkAsync(Guid gameNightId, CancellationToken ct = default);

    /// <summary>The published tables behind a signed tables link, first names only. No sign-in.</summary>
    Task<ApiResult<PublicTablesView>> GetPublishedTablesAsync(string token, CancellationToken ct = default);

    /// <summary>Organisers: where the current night stands, and the WhatsApp reminder text.</summary>
    Task<ApiResult<DashboardView>> GetDashboardAsync(CancellationToken ct = default);

    // The club's look, on every page (docs/design.md, Layout and club theme).

    Task<ClubLookView> GetClubLookAsync(CancellationToken ct = default);

    /// <summary>Organisers: choose the club's theme by name (neutral, ssbg).</summary>
    Task<ApiResult<ClubLookView>> SetThemeAsync(string theme, CancellationToken ct = default);

    // The signed-in member's emails.

    Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetMyChannelsAsync(CancellationToken ct = default);
    Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetMyChannelAsync(string kind, bool on, CancellationToken ct = default);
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

/// <summary>An offered game; Expansions and the host's player range come from the nomination(s) (FR-037).</summary>
public sealed record OfferedGameView(
    GameView Game, IReadOnlyList<string> HostNames, int RankedCount, bool FitsTheNight, IReadOnlyList<PickerView> PickedBy,
    IReadOnlyList<string>? Expansions = null, int? MinPlayers = null, int? MaxPlayers = null);

/// <summary>Someone who picked a game, and at what position (1 = first). Votes are open (FR-018).</summary>
public sealed record PickerView(string FirstName, int Position);

/// <summary>One person coming, with their picks in order (FR-018, FR-032).</summary>
public sealed record ParticipantView(Guid Id, string FirstName, bool HasAccount, IReadOnlyList<Guid> Picks, IReadOnlyList<Guid> Ok);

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
    int MaxRanks,
    IReadOnlyList<ParticipantView> Participants,
    Guid? SignedInAs)
{
    public bool VotingOpen => Phases.Any(p => p.Kind == "Voting" && p.State == "Open");
}

public sealed record BallotInput(IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No);

public sealed record BallotView(Guid PersonId, IReadOnlyList<Guid> Ranks, IReadOnlyList<Guid> Ok, IReadOnlyList<Guid> No, DateTimeOffset? UpdatedAt);

public sealed record ScoreView(string GameName, decimal Score, int Supporters, bool Elected, bool Runs);

public sealed record SeatingTableView(int TableNo, string GameName, PersonView Host, int MinPlayers, int MaxPlayers, IReadOnlyList<PersonView> Seats)
{
    public bool Full => Seats.Count >= MaxPlayers;
    public bool BelowMinimum => Seats.Count < MinPlayers;
}

/// <summary>A table as members see it: game and first names only.</summary>
public sealed record PublicTableView(int TableNo, string GameName, string HostFirstName, IReadOnlyList<string> FirstNames);

public sealed record SeatingView(
    Guid GameNightId,
    string ClubName,
    DateOnly Date,
    string ScoringMethod,
    IReadOnlyList<ScoreView> Scores,
    IReadOnlyList<SeatingTableView> Tables,
    IReadOnlyList<PersonView> Unseated,
    IReadOnlyList<int> TablesBelowMinimum,
    IReadOnlyList<PublicTableView> Preview,
    bool Published,
    bool HasUnpublishedChanges,
    DateTimeOffset? PublishedAt,
    string TablesLink);

public sealed record PublishView(bool First, IReadOnlyList<string> Told, IReadOnlyList<string> Unseated, IReadOnlyList<int> TablesBelowMinimum);

public sealed record PublicTablesView(string ClubName, DateOnly Date, TimeOnly StartTime, string Venue, IReadOnlyList<PublicTableView> Tables);

public sealed record GameSearchHitView(int BggId, string Name, int? Year);

/// <summary>
/// One of the host's nominations: players within BGG's range, up to AllowedMax when a chosen BGG expansion
/// supports more; Available is BGG's expansion list less those already added (FR-037).
/// </summary>
public sealed record MyNominationView(
    Guid NominationId, GameView Game, bool Preferred, int MinPlayers, int MaxPlayers, bool FitsTheNight,
    IReadOnlyList<string> Expansions, IReadOnlyList<ExpansionChoiceView> Available, int AllowedMax);

/// <summary>An expansion BGG lists for a game.</summary>
public sealed record ExpansionChoiceView(int BggId, string Name);

/// <summary>A club member; Role is null for an account holder who hasn't joined.</summary>
public sealed record MemberView(Guid Id, string Name, bool HasAccount, string? Role);

public sealed record OpenLinkControlView(Guid GameNightId, DateOnly Date, string Link, bool Closed);

public sealed record MembersView(string InviteLink, OpenLinkControlView? OpenLink, IReadOnlyList<MemberView> Accounts, IReadOnlyList<MemberView> NameOnly);

public sealed record HostCallView(
    Guid GameNightId,
    DateOnly Date,
    PhaseView? HostCall,
    int MaxNominations,
    bool CanNominate,
    IReadOnlyList<MyNominationView> Mine);

public sealed record StageView(string Name, string State, string? When);

public sealed record DashboardView(
    Guid GameNightId, string ClubName, DateOnly Date, TimeOnly StartTime, string Venue,
    IReadOnlyList<StageView> Stages, bool TablesPublished, int Registered, int Capacity, int Offered, int Picked,
    string WhatsAppReminder);

public sealed record ChannelSettingView(string Kind, string Label, bool On);

/// <summary>The club's name and theme; Themes lists the ones an organiser can choose.</summary>
public sealed record ClubLookView(string ClubName, string Theme, IReadOnlyList<string> Themes);
