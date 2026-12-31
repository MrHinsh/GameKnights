# seating

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Seating/` ([README](../../../src/Seating/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

- Tables, seats, previous seats, the draft and the published tables, and the organiser's changes by hand. It is the only system that
  writes seats.
- The history of every build.
- The table building strategies: By hand, Borda and STV.
- Each game's points, which it works out.
- The placement rules people see as Policies: which are on and in what order at each level, and each rule's own data,
  such as the keep-apart pairs.
- The table analyses, the tables CSV and the print view.
- The club's points per rank, default table building strategy and newcomer nights (`ClubTableBuildingDefaults`).

The app has no swaps between players and no Fairness rule, and tables are not filled by players claiming seats. People
can take a [spare seat](behaviour.md#spare-seats) themselves once tables are out.

### What a night keeps

Seating fixes what each night builds with when it opens, and keeps it: the strategy, the points and the night's own
policy list ([a night runs from its own settings](../architecture.md#data)). Each kept draft stores its
[rule data](../lexicon.md#seating) (`SeatingSnapshot.RuleData` in the proposals JSON), and merges repoint the people
in it.

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Tables | `/n/{link}/nights/{nightId}/tables`, and on the Night page | Members |
| Build tables | `/organiser/build-tables` | Organisers |
| Policies | `/organiser/policies`; for a series `/organiser/series/{id}/policies`; for a night `/organiser/nights/{id}/policies` | Organisers |
| Print the night | `/organiser/nights/{nightId}/print` | Organisers |

`/organiser/seating` redirects to Build tables, and `/organiser/placement-rules` redirects permanently to Policies.

## API and MCP tools

The checked list is `tests/Architecture/ParityTests.cs`. Seating's operations are under
`/api/game-nights/{id}/seating/…` and `/api/seating/placement-rules/…`.

| Moment | MCP tool |
| --- | --- |
| See where I am sitting | `where_am_i_sitting` |
| See points and voters by game, the draft and who is not seated | `get_build_tables` |
| Choose the table building strategy | `choose_table_building_strategy` |
| Preview a method, keep drafts to compare; use one | `propose_tables`, `adopt_tables_proposal` |
| Set the number of games to run; choose the games that run | `set_games_to_run`, `set_games_that_run` |
| Change the night's points per rank | `set_night_points` |
| Add, drop or change the game of a table | `add_table`, `remove_table`, `swap_table_game` |
| Seat, move or unseat a person; seat a table's 1st choices | `seat_person`, `seat_first_choices` |
| Change a table's host and its fewest and most players | `set_table`, `set_table_players` (no screen) |
| Publish the tables; the answer gives the people coming who have no seat (`unseated`, on `PublishView`) and who was told (`told`) | `publish_tables` |
| See History, each build with its `firstChoices` (`TablesBuildView`; empty for an older build), and restore a build | `list_tables_builds`, `restore_tables_build` |
| Compare drafts by Demand vs seats and Forecast tables | `get_table_analyses` (no screen) |
| Policies at club, series or night level | `get_policies`, `set_policies` |
| One night's placement rules | `get_placement_rules`, `set_placement_rules`, `clear_night_placement_rules` |
| A policy's settings | `set_placement_rule_settings` |
| Keep two people apart | `add_keep_apart_pair`, `remove_keep_apart_pair` |
| Mark someone new or not new | `mark_newcomer` |
| Export the tables as CSV | `export_tables_csv` |

- **Until voting has closed,** every building and publishing operation and tool is refused with
  [`voting-open`](../rules.md#phases).
- **Every Build tables tool except `get_build_tables`** finds the night with `GET /api/game-nights/current`.
- **A table's `hostId` is optional** on `PUT /api/game-nights/{id}/seating/draft/tables/{tableNo}`; left out, the host
  stays.
- **The print view has no tool:** an assistant gets the same lists as CSV.

### What the queries give

**Published tables**

- Other modules and the API read Seating through `ISeatingQueries`. None of its queries reads a draft or a proposal.

| Query | Gives |
| --- | --- |
| `GetPublishedAsync` | The published tables of one night or many |
| `GetTableOfAsync` | The table one person is at |
| `GetNightsWithPublishedTablesAsync` | Which nights have published tables |
| `CountPublishedTablesAsync` | How many published tables a night has |
| `GetNightPointsAsync` | The points an organiser set for the night, if any |
| `GetNightOpeningPointsAsync` | The points the night opened with |

**The Tables page**

- It reads `GET /api/n/{link}/nights/{id}/tables` (`GetNightTablesAsync`, a `NightTablesView`): the night's date,
  start time and venue, its published tables, the viewer's own table and the offered games that got no table
  (`gamesNotRun`, empty until tables are published). The API composes it from GameNights', Selection's and Seating's
  answers. It reads no ballots or waiting list, and the Night page and My picks don't read the games not run.
- For `gamesNotRun` it reads the offered games' ids and the published tables' game ids, then the names of the ones left.
- An id sent as `you` counts only when it is the signed-in person, or the name-only member this browser's cookie
  remembers. Anyone else gets the page without a table of their own.
- `where_am_i_sitting` gives the caller's own table, `gamesNotRun` and `previousSeat`.

**The previous seat**

- `previousSeat` (a `PreviousSeatDto`: `tableNo`, `gameId`, and `gameName`, which the API adds) is empty when the latest
  publish didn't change where the person sits. Once tables are published, it reads that person's row for that night.
- The night's read gives it [when asked](../game-nights/README.md#what-the-queries-give).

**Build tables**

- Only the API's own Build tables screen reads the draft (`IArrangeSeating`), with the voters by game in the same
  answer.
- In its check, the kind of problem for someone coming with no seat is `Unseated`.
- History gives each build's number of tables, counted in the database, and not its draft.
- Each person not seated, each person seated and each person who wants a game has `anyGame`, `no` (the ids of the
  games they marked "Not for me") and `preferredComplexity`: Light, Medium or Heavy, or null where they didn't say.
  `anyGame` false with nothing ranked or OK means no picks.
- A table and an offered game each have a `gameId`, which the ids in `no` match, and a table has its game's BGG
  `weight` (0 when none is known).
- Games' weights come from Library (`GetWeightsAsync`). They are read when a strategy other than By hand runs and
  someone on any game said how heavy, and for Newcomers off heavy games when that rule is on.

**Policies**

- Each rule belongs to one feature: Keep apart, Newcomers or Table size (`PolicyFeature.TableSize`).
- The policies answer names its series (`seriesName`) or its night (`nightDate`); the answer to a change leaves both
  out.
- The placement rules and policies answers, and every change that answers with them, give these only when asked:

| Parameter | Gives | Who asks |
| --- | --- | --- |
| `includePairs` | Keep-apart pairs | The club's Policies page; the tools |
| `includePeople` | Everyone a pair can be chosen from | The club's Policies page; the tools |
| `includeNewcomers` | The people marked new | The tools |

- The policies list on Build tables and Club settings, and a series' or a night's policies, ask for none of them.
- Who is new comes from `IManagePlacementRules.GetNewcomersAsync`, which Members and Home use.

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Table building | By hand (default), Borda, STV | `src/Seating/TableBuilding/` |
| Placement rules | Keep-apart pairs, Newcomers off heavy games, Prefer tables of at least N | `src/Seating/PlacementRules/` |
| Table analyses | Demand vs seats, Forecast tables | `src/Seating/Analyses/` |

Each placement rule says whether it needs games' weights, who is new, both or neither (`IPlacementRule.Needs`, a
`PlacementRuleNeeds`: `Weights`, `Newcomers`, `None`), and Seating reads only that. What it says of a seat is
its `PlacementVerdict`: `Allow`, `Block`, `Prefer` or `Avoid`. `Avoid` counts against a seat by as much as `Prefer` counts for
one; Newcomers off heavy games answers with it, and Build tables' suggestion about a newcomer at a heavy game comes from
it. Prefer tables of at least N is `PreferTablesOfAtLeast`, with
one setting, `minimumPlayers`: a whole number of 2 or more, 4 by default, set at the club, a series or a night. Each
strategy's README gives its steps and settings.

## Related

- Rules: [Table rules every draft keeps, Table building strategies, Placement rules](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Table building, Placement rules, Analyses and
  forecasts).
