# seating

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Seating/` ([README](../../../src/Seating/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns today

Tables, seats, the draft and the published tables; the organiser's changes by hand; the history of every build;
the table building strategies (By hand, Borda, STV); the placement rules people see as Policies, which are on and
in what order at each level, and each rule's own data such as the keep-apart pairs; the table analyses; the tables
CSV and the print view. It is the only system that writes seats, and it works out each game's points.

A night runs from what it opened with: Build tables reads the strategy Seating fixed when the night opened (else
GameNights' stored one for an older night, else By hand; never the club's live default) and the night's own policy list, frozen when it opened. Each kept draft stores the
keep-apart pairs and newcomers it was built with (`SeatingSnapshot.RuleData` in the proposals JSON), and merges
repoint them. It owns the club's points per rank, default table building strategy and newcomer nights
(`ClubTableBuildingDefaults`, #117) and fixes each night's strategy and points when it opens. Before saving new
defaults it fixes, in the same save, every night from `GetOpenOrRestorableAsync` (open nights and every cancelled
night dated today or later) not fixed yet, with the values still in force. Its upgrade steps
`CopyClubTableBuildingDefaults` and `FillNightTableBuilding` copy the club's values from Membership and fix older
open nights' strategies. Its upgrade step `FreezeOpenNightPolicies` gives nights opened before freezing their list, once, at
start-up.

With #139, not built yet: people taking a spare seat themselves once tables are out ([behaviour.md](behaviour.md), "Spare
seats"). Its API operations and MCP tools are not named yet.

Not here: players claiming seats as the way tables are filled, swaps between players and the Fairness rule
(Feature issues #9 and #11); a screen for the analyses (#22).

## Screens

| Page | Route | Who |
| --- | --- | --- |
| Tables | `/n/{link}/nights/{nightId}/tables`, and on the Night page | Anyone with the link |
| Build tables | `/organiser/build-tables` (`/organiser/seating` redirects here) | Organisers |
| Policies (one page; Club, Series and This night scopes; Series and Night control open it at their scope) | `/organiser/policies` | Organisers |
| Print the night | `/organiser/nights/{nightId}/print` | Organisers |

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
| Publish the tables | `publish_tables` |
| See History and restore a build | `list_tables_builds`, `restore_tables_build` |
| Compare drafts by Demand vs seats and Forecast tables | `get_table_analyses` (no screen) |
| Policies at club, series or night level | `get_policies`, `set_policies` |
| One night's placement rules | `get_placement_rules`, `set_placement_rules`, `clear_night_placement_rules` |
| A policy's settings | `set_placement_rule_settings` |
| Keep two people apart | `add_keep_apart_pair`, `remove_keep_apart_pair` |
| Mark someone new or not new | `mark_newcomer` |
| Export the tables as CSV | `export_tables_csv` |

With #45, not built yet: every Build tables tool except `get_build_tables` finds the night with `GET /api/game-nights/current`; a table's `hostId` is
optional on `PUT /api/game-nights/{id}/seating/draft/tables/{tableNo}`, and left out the host stays.

Other modules and the API read Seating through `ISeatingQueries`. With #45, not built yet, it gives the published tables of
one night or many (`GetPublishedAsync`), the table one person is at (`GetTableOfAsync`), which nights have published tables
(`GetNightsWithPublishedTablesAsync`), how many a night has (`CountPublishedTablesAsync`) and the points an organiser set
for the night, if any (`GetNightPointsAsync`; the points it opened with are `GetNightOpeningPointsAsync`). None of these
reads a draft or a proposal. The Tables page reads `GET /api/n/{link}/nights/{id}/tables` (`GetNightTablesAsync`, a
`NightTablesView`, in place of the unused `PublicTablesView`): the night's date, start time and venue, its published tables and the viewer's own table. An id sent as
`you` counts only when it is the signed-in person, or the name-only member this browser's cookie remembers; anyone else
gets the page without a table of their own. The policies answer names its series (`seriesName`) or its night
(`nightDate`). The placement rules and policies answers, and every change that answers with them, give Keep-apart pairs,
everyone a pair can be chosen from, and the people marked new only when asked (`includePairs`, `includePeople`,
`includeNewcomers`). The Policies page for the club asks for pairs and people, and the tools for all three; the policies list
on Build tables and Club settings, and a series' or a night's policies, ask for none. Who is new comes from `IManagePlacementRules.GetNewcomersAsync`, which Members and Home use, and the teach
default from `IManagePlacementRules.TableTeachByDefaultAsync`, which Host games uses. Only the API's own Build tables
screen reads the draft (`IArrangeSeating`), with the voters by game in the same answer. History gives each build's number of
tables, counted in the database, and not its draft.

With #137, not built yet: every building and publishing operation and tool is refused with "voting-open" until the night's voting has
closed. Today tables can be built and published while voting is open, and publishing closes it. The print view has no tool: an assistant gets the same lists as CSV.

## Extension points

| Point | Built | Folder |
| --- | --- | --- |
| Table building | By hand (default), Borda, STV | `src/Seating/TableBuilding/` |
| Placement rules | Keep-apart pairs, Newcomers off heavy games, Newcomers at teaching tables, Players who need a teach at teaching tables (the last two are built today; #137 removes them); with #137, not built yet, Prefer tables of at least N. With #45, not built yet, each rule says whether it needs games' weights or who is new (`IPlacementRule.Needs`), and Seating reads only that | `src/Seating/PlacementRules/` |
| Table analyses | Demand vs seats, Forecast tables | `src/Seating/Analyses/` |

Each strategy's README gives its steps and settings.

## Related

- Rules: [Table rules every draft keeps, Table building strategies, Placement rules](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Table building, Placement rules, Analyses and
  forecasts).
