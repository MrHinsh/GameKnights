using System.Text.Json.Serialization;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;

namespace GameKnights.Api.Client.Screens;

// The signed-in account holder's own view of the club, across capabilities (GameKnights.Api's MeScreen):
// what the MCP server's tools and the screens show a person about themselves.

/// <summary>Who is signed in: their person id, name and role in the club (Member or Organiser; null if not yet a member), and whether they are a system admin (FR-050).</summary>
public sealed record MeView(Guid Id, string Name, string? Role, bool SystemAdmin = false, SignInView? SignIn = null, NotificationsEmailView? NotificationsEmail = null);

/// <summary>
/// The club as the caller sees it, for the frame around every page: its name and theme for anyone, their Your name for anyone
/// signed in with an account, and the club link's path for a club member. What they may not have is left out of the answer.
/// </summary>
public sealed record MyClubView(
    string ClubName, string Theme,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ClubLink = null);

/// <summary>How the person signs in, read only (FR-027b): the provider ("Google") and the name or email shown ("Signed in with Google as …"). Never changed on the site.</summary>
public sealed record SignInView(string Provider, string Display);

/// <summary>Where the club's emails go (FR-027b): the address, or null for no emails; Confirmed is true for the verified sign-in email it started as.</summary>
public sealed record NotificationsEmailView(string? Address, bool Confirmed);

/// <summary>Set, change or clear (null or empty) the notifications email.</summary>
public sealed record NotificationsEmailChange(string? Email);

/// <summary>The current night, by id and date.</summary>
public sealed record CurrentNightView(Guid GameNightId, DateOnly Date);

/// <summary>The signed-in person's next night, by id and date: the next one they are coming to, or else the current night.</summary>
public sealed record MyNextNightView(Guid GameNightId, DateOnly Date);

/// <summary>
/// Where the signed-in person sits on one night: nothing until its tables are published; then their table
/// (game, host, people by "Your name"), or null when they were not seated.
/// </summary>
public sealed record MyTableView(Guid GameNightId, DateOnly Date, bool TablesPublished, PublicTableView? Table, bool Hosting);

/// <summary>My account (board 22): the signed-in member's name, sign-in email (theirs, not changed here) and optional BoardGameGeek username.</summary>
public sealed record MyAccountView(Guid Id, string Name, string? Email, string? BggUsername, string? BgaUsername = null, SignInView? SignIn = null, NotificationsEmailView? NotificationsEmail = null, NightPresentation? NightPresentation = null, NightPresentation ClubNightPresentation = NightPresentation.WholeNight);

/// <summary>A change to My account: the display name, the BoardGameGeek username (empty or null clears it) and the Board Game Arena username (null keeps it, empty clears it).</summary>
public sealed record MyAccountChange(string Name, string? BggUsername, string? BgaUsername = null);

/// <summary>
/// The one-time claim step (FR-006a, T234): whether the signed-in member still has it, and the club's
/// name-only members to pick from (never accounts).
/// </summary>
/// <remarks>Never the whole list (UX-0003): with no <see cref="Query"/>, up to 5 suggested from the sign-in name; with one, up to 8 matches for it.</remarks>
public sealed record ClaimStepView(bool Show, IReadOnlyList<ClaimNameOption> Names, string? Query = null);

public sealed record ClaimNameOption(Guid Id, string Name);

/// <summary>Which name is mine, or <see cref="None"/>: "None of these, I'm new".</summary>
public sealed record ClaimNameInput(Guid? PersonId, bool None = false);

/// <summary>A member's claim, on the organiser dashboard until dismissed or undone.</summary>
public sealed record ClaimNoticeView(Guid AccountId, string AccountName, Guid NameOnlyId, string Name, DateTimeOffset At);
