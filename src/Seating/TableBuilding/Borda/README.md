# Borda (Seating › TableBuilding)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Automatic seating must honour the shared snapshotted target-four soft preference only after supported/recommended game counts and stronger policies. Keep scoring at approved points; four is not a new vote weight or an independent hardcoded algorithm shortcut. Historical exact sheet replay remains required.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Seating about 50 people by hand takes an evening. Borda gives the organiser a first draft from the votes, using the same points as the club's sheet, which they then change by hand.

## What it allows

- Organisers get a draft of the games that run and the seats in one step.
- Organisers change the draft by hand before publishing.

## How it works

1. Each game's points: 3 for a 1st, 2 for a 2nd, 1 for a 3rd and 0.5 for OK by default (the club's settings); 4th and lower score 0. A choice scores for the place it holds: a 3rd alone scores as a 3rd (#113, FR-018).
2. Each host runs at most one game: their preferred one when it can run, else their best scored.
3. A game can run when it has points and its supporters and host reach its minimum players, counting the people who will play any game and didn't mark it "Not for me". Those add no points, so a game nobody picked doesn't run. Two hosts of one game both run only if supporters fill both tables' minimums.
4. The best scored games run, up to the night's table limit when one is set. The limit caps the games, never the players at a table.
5. People are seated in rounds: everyone's 1st choice, then 2nd, then 3rd, then a game they ticked OK, while seats last, in the order they registered.
6. People who will play any game (#113, FR-021) are seated after all of them, in the order they registered: first to bring tables short of players up to their minimum, the best scored first, then each at the table the soft rules prefer for them, else the one with the fewest people. Someone who said light, medium or heavy sits at a table of that weight, or the closest with room, before any of that: they fill a short table only when it is that one (FR-027, `ComplexityDistance`). They never sit at a game they marked "Not for me", and hard rules hold. A table still short then doesn't run, and the seats are drawn again without it. Those wishes never leave more people on any game without a seat than if nobody had said one: when they would, some give way and those people fill a table short of players, whatever its weight. When a seat comes free later, someone who said how heavy moves to it if it is nearer and their own table can spare them.
7. People who didn't vote stay on the Not seated yet list.
8. The same ballots always give the same tables, whatever order they arrive in.

---

## Settings

From BordaSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | BordaSettings has no settings of its own; the points per rank are the club's (PointsPerRank) | — |

## Journeys

### Organiser

- Draft the tables with Borda → Build tables (/organiser/build-tables), POST /api/game-nights/{id}/seating/build with Borda.
- Change the draft and publish → Build tables, as By hand.

### Host

- None. A host is seated at their own table when their game runs.

### Attendee

- None until tables are published; then the tables on the club link (/n/{link}/nights/{nightId}).

## Technical

- **Extension point interface:** ITableBuildingStrategy in GameKnights.Seating.Contracts.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own.
- **Projects:** GameKnights.Seating.TableBuilding.Borda (core).
- **Status:** built. Hard placement rules keep a person from a seat (they get their next choice); soft rules order who gets a contested seat.
