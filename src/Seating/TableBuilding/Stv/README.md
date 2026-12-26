# Stv (Seating › TableBuilding)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

The shared prefer-four policy is a lower-priority snapshotted seating preference, not an STV ballot/quota change. Supported/recommended ranges and stronger policies win. OK marks count as an equal last choice (decided 2026-12-14, T281); STV is never refused for them.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Borda runs the most popular games but can leave a popular game oversubscribed. STV fills each table up to the seats it has, from the people who want it most, and passes everyone else on to their next choice, so more people get a game they ranked.

## What it allows

- Organisers get a draft of the games that run and the seats in one step, with the number of games proposed or set by them.
- Organisers see any warnings (few ranks, draws) and change the draft by hand before publishing.

## How it works

1. Each nomination is its own table. Its quota is its seat limit: the host's maximum players (the host takes one seat).
2. Each person backs their highest-ranked game still running; an empty place is passed over. Their OK marks are an equal last choice: once all their ranked games are out, their vote is split equally across their OK games still running (T281). The split is for counting only: seats go to whole people, nobody is seated twice, and the count is exact and the same whatever order the ballots come in.
3. A table whose backers fill its seats is elected. Who stays: those who ranked it higher, by the place it holds on their ballot (a 3rd alone is a 3rd, #113, FR-018; OK backers come after everyone who ranked it), then those with no other choice left, then soft policies in the organiser's order, then a seeded draw. The rest move on, as whole people, to their next choice. A split backer seated at one table no longer counts for another; a table that falls short without them waits for the next round, and a split backer still waiting at the end takes one seat at the emptiest of their OK tables with room.
4. A host runs one game: once one of their tables is elected, their other nominations drop out.
5. When no table fills, the weakest (fewest backers) drops out; a tie goes to the seeded draw. A table short of players that people who will play any game can bring up to its minimum, the best backed first, is not the one to drop (#113, FR-021).
6. It stops when the games left all reach their minimum players and are no more than the number of games to run (the organiser's number and the table limit, where set).
7. People who will play any game are no part of the count. Once everyone with picks is seated they fill the tables short of players, then each takes a seat at the table the soft rules prefer for them, else the one with the fewest people (someone who said light, medium or heavy: at a table of that weight, or the closest with room, before any of that; FR-027); never at a game they marked "Not for me" (read under STV for them alone), and hard rules hold. If a rule keeps them from filling a table counted on them, the count is run again without it. Those wishes never leave more people on any game without a seat than if nobody had said one: when they would, some give way and those people fill a table short of players, whatever its weight. When a seat comes free later, someone who said how heavy moves to it if it is nearer and their own table can spare them.
8. People with no game left, and people who didn't vote, stay on the Not seated yet list.
9. The seed comes from the night and is in the audit trail (TablesBuilt), so the same ballots give the same tables.
10. A night that allows 3 ranks or fewer gets a warning: STV will likely leave many people unseated.

---

## Settings

From StvSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | StvSettings has no settings; the quota is each table's seat limit | — |

## Compatibility

Martin's 2026-12-14 decision (T281) replaces the 2026-12-11 T254 refusal: STV runs on ballots with OK
marks, counting them as an equal last choice, and is never shown as not available for them. A night that
starts as STV shows the OK mark on My picks and hides the no mark (T297); the low-rank warning
remains nonblocking.

## Journeys

### Organiser

- Draft the tables with STV → Build tables (/organiser/build-tables), POST /api/game-nights/{id}/seating/build with Stv and, optionally, gamesToRun; MCP choose_table_building_strategy.
- Change the draft and publish → Build tables, as By hand.

### Host

- None. A host is seated at their own table when their game runs.

### Attendee

- None until tables are published; then the tables on the club link (/n/{link}/nights/{nightId}).

## Technical

- **Extension point interface:** ITableBuildingStrategy in GameKnights.Seating.Contracts. Returns warnings with its proposal.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own.
- **Projects:** GameKnights.Seating.TableBuilding.Stv (core).
- **Status:** built. Hard placement rules keep a person from a seat; soft rules order who stays at a full table (FR-045). The old Selection/VoteScoring/Stv (minimum-players quota, fractional surplus) is removed (T135).
