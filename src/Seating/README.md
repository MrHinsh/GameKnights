# Seating

## Scope and acceptance

Q01 freezes opened-night policy order/settings; explicit organiser night changes remain allowed. Q46 adds configurable soft target four, respecting game-supported/recommended counts, host ranges and stronger policies; host counts once, organiser final say. Analyses/proxy/print and responsive corrections need approved visuals. Cross-module commands/inbox ownership/live fallback remain recorded architecture gaps.

[Approved decisions](../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Seating about 50 people by hand took an organiser an evening. Seating decides who sits where, gives the organiser a draft to adjust, and tells everyone once tables are published. The organiser always has the final say.

## What it owns

Tables, seats, the draft and the published tables; the organiser's overrides; and, once built, the placement rules, which are on and in what order, and each rule's own data (such as the keep-apart pairs). Table building is being reworked (tasks T130 to T146 in docs/archive/001-first-slice/tasks.md). Built so far: By hand (the default), Borda and STV as table building strategies, each game's points and voters by place under every strategy, the organiser's number of games, and a table limit that caps games and never players. With no tables yet, a strategy's draft becomes the tables; once there are tables, building again never replaces them: the new draft is kept to compare (up to six), and the tables change only when the organiser uses one. Seating, moving and unseating by hand, changing a table, and publishing (warning about anyone unseated or any short table, never blocking) are the Seating core's own rules (`Domain/HandSeating.cs`); there is no seating approach or allocator slot.

Projects: `GameKnights.Seating` (Domain/, Application/, Data/ and Api/), `GameKnights.Seating.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Seating.Razor` (screens).

## Extension points

- [TableBuilding](TableBuilding/README.md): how a night's games and seats are drafted: By hand (default), Borda and STV.
- [PlacementRules](PlacementRules/README.md): rules on top of every strategy, hard or soft, chosen and ordered by the organiser: Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables, Players who need a teach at teaching tables.
- [Analyses](Analyses/README.md): what is shown beside a draft.
- PlacementRules (specified, not built; tasks T157 to T164 in docs/archive/001-first-slice/tasks.md): rules about where a person may or should sit, applied on top of whichever table building strategy runs, so no strategy has its own copy. Each rule is hard (must not be broken) or soft (a preference) and answers one check: allow, block or prefer, with a plain-language reason. The organiser chooses which rules are on and their order, can change that for one night, and can override any rule on any seat. Each rule will be a strategy in its own folder, `PlacementRules/<Name>/`, with its settings, help, organiser admin page and its own data: `KeepApart`, `NewcomersOffHeavyGames`, `NewcomersAtTeachingTables` and `NeedsATeachAtTeachingTables` (Players who need a teach at teaching tables, task T171) first, then `Fairness`. Who is a newcomer is not a rule's data: it is Membership's newcomer mark. Nor is a voter's "Needs a teach" or "Knows the game": that is on their ballot, in Selection. No folder exists yet.

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): Build tables boards [16 v3](../../docs/design-canvas/BuildTables.v3.dc.html) and [16b v3](../../docs/design-canvas/BuildTablesPhone.v3.dc.html) (T280; board 16 and board 9, [Seating.dc.html](../../docs/design-canvas/Seating.dc.html), is the page it replaced); published tables [board 4](../../docs/design-canvas/Tables.dc.html). Policies (the placement rules page) has no board yet.

- Build tables (`/organiser/build-tables`; the old `/organiser/seating` redirects here), one workspace laid out as boards 16 v3 and 16b v3 (T280): it opens on the soonest night not yet past, and the date in the header switches between the open nights (`?night=`). The header counts seated, tables against the limit and first choices, says draft or published, and has the one Publish, which counts the problems and confirms first. The tools are Games by points (tick a game to run it; voters, games to run and points, the night's policies and On paper: Print the night, Registrations CSV and Tables CSV, FR-030), the auto build methods with Rebuild (with tables, a method shows a preview on the cards to use or undo), Undo and Redo (Ctrl+Z), Add table, Clear all, Checks (problems and suggestions, each with its fix) and History. Table cards are three across on a desktop and one column on a phone; a card's actions are Focus, Who wants this (seat from it), Swap game, Teaching (table teach and a tutorial link) and Remove table. People move with "Seat X at…", by dragging on a desktop, or with one click from Not seated into the focused table. On a phone the tools are a bottom sheet, Not seated is a bar that expands, and tapping a card shows its actions. History lists every build of the night (`TablesBuild`: the first auto build, each use of a method, clearing, and each restore), kept forever (NM-42); restoring one makes it the draft and adds an entry, and after publishing it waits for a re-publish. Styles are in `GameKnights.Seating.Razor/wwwroot/buildTables.css`, theme roles only. Every change is saved to the draft as it is made.
- Print the night (`/organiser/nights/{nightId}/print`, organisers only): the published tables and everyone registered with their picks (not when or how each signed up: the Registrations CSV keeps that), with a print stylesheet that leaves out the top bar and buttons, so the night can run on paper if the app fails. Also linked from Night control.
- Tables: the published tables, on the club link's night page (`/n/{link}/nights/{nightId}`), each person by their "Your name", no account needed.

## AI assistant tools (MCP)

`GameKnights.Seating.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../docs/archive/001-first-slice/contracts/mcp-tools.md).

- `where_am_i_sitting`: your table once the tables are published. (`TableTools`)
- Organisers, the night on paper (`ExportTools`): `export_tables_csv`, the published tables as CSV text, one row per player. The print view has no tool: an assistant gets the same lists as CSV.
- Organisers, Build tables (`BuildTablesTools`): `get_build_tables` (points and voters by game, strategies, draft tables, not seated yet), `choose_table_building_strategy` (By hand, Borda or STV, with the number of games if wanted), `set_games_that_run`, `seat_person` (someone who hasn't signed up is signed up in the same step, by proxy), `seat_first_choices` (everyone not seated whose 1st choice is a table's game, in sign-up order, until it is full; `POST /api/game-nights/{id}/seating/tables/{tableNo}/first-choices`), `set_table` (a table's host and its fewest and most players; `PUT /api/game-nights/{id}/seating/draft/tables/{tableNo}`), `set_table_players` (only its fewest and most players; the host stays, M101), `list_tables_builds` and `restore_tables_build` (History, T280, M138), and `publish_tables`.
