# Quickstart: validating #101

## Prerequisites
- .NET 10 SDK, Playwright browsers installed by the build, WSL Containers for anything containerised.
- The seeded club (43-person night, 275 name-only members) and the long-name seed (120 attendees).

## Automated
1. `./Build.ps1` (unit, API, architecture, parity, help tests).
2. `./Build.ps1 -Target EndToEnd` (accessibility, target size, `ResponsiveGuardTests`).
   Expect: no overflow at 320/390/1280; budgets per FR-101-1/FR-315-1; deliberately widening one page makes the guard fail.
3. API contract tests: each list operation with and without parameters returns the same rows when no parameters are given (see [contracts/api-and-mcp.md](contracts/api-and-mcp.md)).

## By hand, per rider, after the manager deploys (`Build.ps1 -Target Deploy -Environment ssbg`)
On a phone and a desktop, both themes:
- Night page: "I'm coming" in the first screen; switch and filters survive a reload.
- Join: type two letters, see at most 8 names with "came before", one tap joins.
- Members: search a name; Matches shows the suggested account; act from the sheet.
- Each of the eight form pages: one Save visible without scrolling.
- Audit, Collection, Past nights, Nights and series: 25 rows, search, page.
- Dashboard, Admin selector, Stats tabs at 390 px.
- Build tables: seat a person through ranked "Seat at…", then Undo.
- MCP: call `suggest_names`, `list_members`, `get_collection` with the new arguments.
