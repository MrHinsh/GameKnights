namespace GameKnights.Api.Client.Screens;

/// <summary>
/// A night on paper (FR-030, US7): everyone registered with their picks, and the published tables, for the
/// print view and the CSV exports. Names are full display names: organisers only. Times are the club's.
/// </summary>
public sealed record NightSheetView(
    Guid GameNightId,
    string ClubName,
    string? NightName,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly ClosingTime,
    string Venue,
    IReadOnlyList<RegistrationRowView> Registrations,
    bool TablesPublished,
    IReadOnlyList<SheetTableView> Tables);

/// <summary>One registration: when and how, and the person's picks (game names), each in its own place with an empty name where one is empty, OK and not for me; or any game, and how heavy where they said.</summary>
public sealed record RegistrationRowView(
    string Name,
    string RegisteredAt,
    string Channel,
    IReadOnlyList<string> Ranked,
    IReadOnlyList<string> Ok,
    IReadOnlyList<string> No,
    bool AnyGame = false,
    string? PreferredComplexity = null);

/// <summary>A published table: its game (with the host's expansions), host and players, host first.</summary>
public sealed record SheetTableView(int TableNo, string Game, string Host, IReadOnlyList<string> Players, string Teaching = "Watch a video", string TutorialLink = "");
