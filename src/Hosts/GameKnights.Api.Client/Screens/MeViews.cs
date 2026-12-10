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
