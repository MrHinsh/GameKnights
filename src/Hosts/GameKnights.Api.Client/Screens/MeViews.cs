using GameKnights.Seating.Contracts;

namespace GameKnights.Api.Client.Screens;

// The signed-in account holder's own view of the club, across capabilities (GameKnights.Api's MeScreen):
// what the MCP server's tools and the screens show a person about themselves.

/// <summary>Who is signed in: their person id, name and role in the club (Member or Organiser; null if not yet a member), and whether they are a system admin (FR-050).</summary>
public sealed record MeView(Guid Id, string Name, string? Role, bool SystemAdmin = false);

/// <summary>
/// Where the signed-in person sits on one night: nothing until its tables are published; then their table
/// (game, host, first names), or null when they were not seated.
/// </summary>
public sealed record MyTableView(Guid GameNightId, DateOnly Date, bool TablesPublished, PublicTableView? Table, bool Hosting);

/// <summary>My account (board 22): the signed-in member's name, sign-in email (theirs, not changed here) and optional BoardGameGeek username.</summary>
public sealed record MyAccountView(Guid Id, string Name, string? Email, string? BggUsername, string? BgaUsername = null);

/// <summary>A change to My account: the display name, the BoardGameGeek username (empty or null clears it) and the Board Game Arena username (null keeps it, empty clears it).</summary>
public sealed record MyAccountChange(string Name, string? BggUsername, string? BgaUsername = null);
