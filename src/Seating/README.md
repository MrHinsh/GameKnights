# Seating

## Scope and acceptance

Q01 freezes opened-night policy order/settings; explicit organiser night changes remain allowed. Q46 adds configurable soft target four, respecting game-supported/recommended counts, host ranges and stronger policies; host counts once, organiser final say. Analyses/proxy/print and responsive corrections need approved visuals. Cross-module commands/inbox ownership/live fallback remain recorded architecture gaps.

[Approved decisions](../../specs/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../specs/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Seating about 50 people by hand took an organiser an evening. Seating decides who sits where, gives the organiser a draft to adjust, and tells everyone once tables are published. The organiser always has the final say.

## What it owns

Tables, seats, the draft and the published tables; the organiser's overrides; and, once built, the placement rules, which are on and in what order, and each rule's own data (such as the keep-apart pairs). Table building is being reworked (tasks T130 to T146 in specs/001-first-slice/tasks.md). Built so far: By hand (the default), Borda and STV as table building strategies, each game's points and voters by place under every strategy, the organiser's number of games, and a table limit that caps games and never players. With no tables yet, a strategy's draft becomes the tables; once there are tables, building again never replaces them: the new draft is kept to compare (up to six), and the tables change only when the organiser uses one. Seating, moving and unseating by hand, changing a table, and publishing (warning about anyone unseated or any short table, never blocking) are the Seating core's own rules (`Domain/HandSeating.cs`); there is no seating approach or allocator slot.

Projects: `GameKnights.Seating` (Domain/, Application/, Data/ and Api/), `GameKnights.Seating.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Seating.Razor` (screens).

## Extension points

- [TableBuilding](TableBuilding/README.md): how a night's games and seats are drafted: By hand (default), Borda and STV.
- [PlacementRules](PlacementRules/README.md): rules on top of every strategy, hard or soft, chosen and ordered by the organiser: Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables, Players who need a teach at teaching tables.
- [Analyses](Analyses/README.md): what is shown beside a draft.
- PlacementRules (specified, not built; tasks T157 to T164 in specs/001-first-slice/tasks.md): rules about where a person may or should sit, applied on top of whichever table building strategy runs, so no strategy has its own copy. Each rule is hard (must not be broken) or soft (a preference) and answers one check: allow, block or prefer, with a plain-language reason. The organiser chooses which rules are on and their order, can change that for one night, and can override any rule on any seat. Each rule will be a strategy in its own folder, `PlacementRules/<Name>/`, with its settings, help, organiser admin page and its own data: `KeepApart`, `NewcomersOffHeavyGames`, `NewcomersAtTeachingTables` and `NeedsATeachAtTeachingTables` (Players who need a teach at teaching tables, task T171) first, then `Fairness`. Who is a newcomer is not a rule's data: it is Membership's newcomer mark. Nor is a voter's "Needs a teach" or "Knows the game": that is on their ballot, in Selection. No folder exists yet.

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): Build tables [board 16](../../docs/design-canvas/BuildTables.dc.html) (board 9, [Seating.dc.html](../../docs/design-canvas/Seating.dc.html), is the page it replaced); published tables [board 4](../../docs/design-canvas/Tables.dc.html). Policies (the placement rules page) has no board yet.

- Build tables (`/organiser/build-tables`; the old `/organiser/seating` redirects here): laid out as boards 16 and 16b: games by points with a tick to run (adds or drops the table), the tables with Focus, "Who wants this" (voters grouped 1st, 2nd, 3rd and OK, one-tap Seat, and "Seat all 1st choices" up to the table's most players), the Not seated yet tray filtered "Voted for this game" (on by default) with pick chips, and Publish; on a phone a folding games picker, table tabs with ‹ › and the tray as a bottom sheet. Strategy and drafts, points and voters by game, and the night's policies fold away below. Every change is saved to the draft as it is made; and On paper: Print the night, Registrations CSV and Tables CSV (FR-030).
- Print the night (`/organiser/nights/{nightId}/print`, organisers only): the published tables and everyone registered with their picks (not when or how each signed up: the Registrations CSV keeps that), with a print stylesheet that leaves out the top bar and buttons, so the night can run on paper if the app fails. Also linked from Night control.
- Tables: the published tables, on the club link's night page (`/n/{link}/nights/{nightId}`), first names only, no account needed.

## AI assistant tools (MCP)

`GameKnights.Seating.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../specs/001-first-slice/contracts/mcp-tools.md).

- `where_am_i_sitting`: your table once the tables are published. (`TableTools`)
- Organisers, the night on paper (`ExportTools`): `export_tables_csv`, the published tables as CSV text, one row per player. The print view has no tool: an assistant gets the same lists as CSV.
- Organisers, Build tables (`BuildTablesTools`): `get_build_tables` (points and voters by game, strategies, draft tables, not seated yet), `choose_table_building_strategy` (By hand, Borda or STV, with the number of games if wanted), `set_games_that_run`, `seat_person` (someone who hasn't signed up is signed up in the same step, by proxy), `seat_first_choices` (everyone not seated whose 1st choice is a table's game, in sign-up order, until it is full; `POST /api/game-nights/{id}/seating/tables/{tableNo}/first-choices`), `set_table` (a table's host and its fewest and most players; `PUT /api/game-nights/{id}/seating/draft/tables/{tableNo}`), `set_table_players` (only its fewest and most players; the host stays, M101), and `publish_tables`.
