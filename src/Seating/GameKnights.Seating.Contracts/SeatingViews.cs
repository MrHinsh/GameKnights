using System.Text.Json.Serialization;
using GameKnights.People.Contracts;

namespace GameKnights.Seating.Contracts;

/// <summary>
/// A draft table. <see cref="Notes"/> says, for each seat in order, why the person is there (Host, 1st, 2nd, 3rd, OK, any game
/// or any light, medium or heavy game, Not for me or nothing). <see cref="GameId"/> is the game a person's <c>No</c> names;
/// <c>Weight</c> the game's BoardGameGeek weight, 0 for none known.
/// </summary>
public sealed record SeatingTableView(
    int TableNo, Guid GameId, string GameName, PersonView Host, int MinPlayers, int MaxPlayers, IReadOnlyList<SeatedView> Seats,
    decimal Points = 0, IReadOnlyList<string>? Notes = null, string? Teaching = null, string? TutorialLink = null,
    IReadOnlyList<SeatRuleView>? Rules = null, Guid? OfferId = null, bool? TableTeach = null,
    IReadOnlyList<WantView>? Wants = null, decimal Weight = 0)
{
    public bool Full => Seats.Count >= MaxPlayers;
    public bool BelowMinimum => Seats.Count < MinPlayers;
}

/// <summary>Someone seated at a draft table; <c>AnyGame</c>: they will play any game, in place of picks (#113, FR-021); <c>No</c>: the ids of the games they marked "Not for me"; <c>PreferredComplexity</c>: how heavy ("Light", "Medium" or "Heavy") someone on any game would like it, null for no preference (FR-027).</summary>
public sealed record SeatedView(Guid Id, string Name, bool HasAccount, bool AnyGame, IReadOnlyList<Guid> No, string? PreferredComplexity = null) : PersonView(Id, Name, HasAccount);

/// <summary>A table as members see it: game and people by "Your name", with how the game is learned and its tutorial link (FR-012a, FR-012b).</summary>
public sealed record PublicTableView(int TableNo, string GameName, string HostName, IReadOnlyList<string> Names, string? Teaching = null, string? TutorialLink = null);

/// <summary>The publish review (FR-025): who was told, who is unseated, short tables and each seat that breaks a hard rule ("Ann at Brass: Keep-apart pairs").</summary>
public sealed record PublishView(bool First, IReadOnlyList<string> Told, IReadOnlyList<string> Unseated, IReadOnlyList<int> TablesBelowMinimum, IReadOnlyList<string>? Breaks = null);

/// <summary>
/// A night's tables as the club link shows them (FR-026): <c>Tables</c> is null until they are published. <c>Table</c> is the one the
/// viewer hosts or sits at, found by who they are; null when they aren't at one, or aren't known.
/// </summary>
public sealed record NightTablesView(DateOnly Date, TimeOnly StartTime, string Venue, IReadOnlyList<PublicTableView>? Tables, PublicTableView? Table);

/// <summary>A table building strategy offered on the Build tables screen.</summary>
public sealed record StrategyView(string Name, string DisplayName, string HowItWorks, string? PlainName = null, string? Plainly = null, string? Disallowed = null);

/// <summary>
/// The board as it stands (T254): the method its draft came from ("ByHand" when none), the changes by hand since,
/// first choices met out of the voters with a 1st choice, and the live problems (counted) and suggestions (not).
/// </summary>
public sealed record BoardView(
    string Method, Guid? FromProposal, int HandChanges, int FirstChoices, int WithFirstChoice,
    IReadOnlyList<BoardItemView> Problems, IReadOnlyList<BoardItemView> Suggestions);

/// <summary>
/// One problem or suggestion: an icon and words (never colour alone), its table, the person a fix would move and
/// the fix's words ("Move Sam to…"). <see cref="Names"/> are the people it is about; for a keep-apart pair, organisers only.
/// </summary>
public sealed record BoardItemView(string Kind, string Icon, string Text, int? TableNo, Guid? FixPerson, string? Fix, IReadOnlyList<string> Names);

/// <summary>One offered game on Points and voters by game: its points, whether it runs, and names by place.</summary>
public sealed record OfferPointsView(
    Guid OfferId, Guid GameId, string GameName, PersonView Host, decimal Points, bool Runs,
    IReadOnlyList<string> First, IReadOnlyList<string> Second, IReadOnlyList<string> Third, IReadOnlyList<string> Ok);

/// <summary>
/// Someone not seated yet, with what they voted for ("1st Brass · 2nd Ark Nova", "Any game", "Any light game", "Any medium game", "Any heavy game", or "No picks").
/// <c>AnyGame</c>: they will play any game, in place of picks (#113, FR-021), so false with nothing ranked or OK means no
/// picks; <c>No</c>: the ids of the games they marked "Not for me"; <c>PreferredComplexity</c>: how heavy someone on any game
/// would like it, null for no preference (FR-027).
/// </summary>
public sealed record UnseatedView(PersonView Person, string Picks, IReadOnlyList<PickView>? Ranked = null, bool AnyGame = false, IReadOnlyList<Guid>? No = null,
    string? PreferredComplexity = null);

/// <summary>One of a person's picks, for an offered game: Place 0 to 2 is their 1st to 3rd choice, 3 is OK.</summary>
public sealed record PickView(Guid OfferId, string GameName, int Place);

/// <summary>The Build tables screen's table building part (FR-019, FR-021, FR-022).</summary>
public sealed record BuildTablesView(
    PointsPerRank Points,
    int? TableLimit,
    IReadOnlyList<StrategyView> Strategies,
    string DefaultStrategy,
    IReadOnlyList<OfferPointsView> Games,
    IReadOnlyList<UnseatedView> Unseated,
    IReadOnlyList<string>? Warnings = null,
    IReadOnlyList<ProposalView>? Proposals = null,
    int? GamesToRun = null,
    bool NightPoints = false);

/// <summary>A kept draft from a strategy, to compare with others and adopt (T134).</summary>
public sealed record ProposalView(
    Guid Id, string Strategy, int? GamesToRun, DateTimeOffset At, IReadOnlyList<ProposalTableView> Tables, int Seated,
    IReadOnlyList<string> Unseated, IReadOnlyList<string> Warnings, int FirstChoices);

/// <summary>One table of a kept draft: its game, host and people's names.</summary>
public sealed record ProposalTableView(int TableNo, string GameName, string Host, IReadOnlyList<string> Players);

/// <summary>A placement rule's result on one seat: a hard rule's warning or a soft rule's hint (FR-045).</summary>
public sealed record SeatRuleView(Guid PersonId, string Rule, bool Warning, string Reason);

/// <summary>
/// One policy as the organiser sees it (FR-044; "placement rule" until 2026-12-10): built or not, on or
/// off, its place and settings, and the feature it is grouped under on the Policies page (NM-16).
/// </summary>
public sealed record PlacementRuleView(
    string Name, string DisplayName, string Kind, string HowItWorks, string Help, bool Built, bool On, int Order, string? Settings,
    string Feature = "", bool? ParentOn = null, string? ParentSettings = null);

/// <summary>Two people kept apart (FR-046). Organisers only.</summary>
public sealed record KeepApartPairView(Guid Id, PersonView PersonA, PersonView PersonB);

/// <summary>
/// The Policies page (/organiser/policies): the club's rules in order, a series' or one night's. Reading a series' gives its
/// name and reading a night's its date; the answer to a change leaves both out. The Keep-apart pairs, the people
/// marked new and everyone to choose from are left out unless asked for (<see cref="PlacementRulesParts"/>), so nobody
/// reads "not given" as "none".
/// </summary>
public sealed record PlacementRulesView(
    IReadOnlyList<PlacementRuleView> Rules,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<KeepApartPairView>? Pairs = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PersonView>? Newcomers = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PersonView>? People = null,
    Guid? GameNightId = null,
    string Scope = "club",
    Guid? ScopeId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SeriesName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? NightDate = null);

/// <summary>What to give with the placement rules: the Keep-apart pairs, everyone to choose from, the people marked new.</summary>
public sealed record PlacementRulesParts(bool IncludePairs = false, bool IncludePeople = false, bool IncludeNewcomers = false)
{
    public static PlacementRulesParts All { get; } = new(true, true, true);
}

/// <summary>Body of PUT placement-rules: the rules in order, each on or off.</summary>
public sealed record PlacementRulesInput(IReadOnlyList<PlacementRuleChoice> Rules);

public sealed record KeepApartPairInput(Guid PersonA, Guid PersonB);

public sealed record NewcomerInput(bool IsNew);

/// <summary>One History entry on Build tables (T280): when, by whom, the method in plain words, seated, tables and problems, and the build a restore came from.</summary>
public sealed record TablesBuildView(Guid Id, DateTimeOffset At, string By, string Method, int SeatedCount, int Tables, int ProblemCount, Guid? RestoredFrom);

/// <summary>An open night Build tables can switch to: its id and date (T280; the page opens on the soonest not yet past).</summary>
public sealed record NightOptionView(Guid Id, DateOnly Date);

/// <summary>
/// Someone who could play a table's game (Who wants this, T280): Place 0 to 2 is 1st to 3rd, 3 is OK; TableNo is where they sit
/// now, null when not seated. Last come the people on any game (<c>AnyGame</c>, #113, FR-021), with no Place, but for those who
/// marked this game "Not for me"; <c>No</c>: the ids of the games they marked so; <c>PreferredComplexity</c>: how heavy someone on
/// any game would like it, null for no preference (FR-027).
/// </summary>
public sealed record WantView(PersonView Person, int? Place, int? TableNo, bool AnyGame = false, IReadOnlyList<Guid>? No = null, string? PreferredComplexity = null);
