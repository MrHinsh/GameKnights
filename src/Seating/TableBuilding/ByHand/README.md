# ByHand (Seating › TableBuilding)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Prefer-four is a configurable snapshotted hint, never a block on organiser adjustment. Supported/recommended player counts and stronger policies inform warnings; organiser remains final authority. Actual print/PDF pagination requires approval and verification, not screen rendering alone.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Organisers know their members: who is new, who should not sit together, who wants to learn a game. By hand leaves the games and the seats to them, as in the sheet, with each game's points and voters beside them.

## What it allows

- Organisers tick the games that run; each gets a table with its host.
- Organisers seat, move and unseat people, by dragging or with "Move to table…".
- Organisers save the draft and publish it.

## How it works

1. By hand keeps the draft as it is; it never seats anyone itself.
2. Ticking a game in Points and voters by game gives it a table with its host seated. A host runs one game, and where the night has a table limit, no more games run than that.
3. Unticking a game removes its table; the people at it return to the Not seated yet list.
4. Everyone registered and not seated is on the Not seated yet list, with what they voted for, "Any game" or "No picks".

---

## Settings

From ByHandSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | ByHandSettings has no settings; the points per rank are the club's | — |

## Journeys

### Organiser

- See each game's points and voters → Build tables (/organiser/build-tables), GET /api/game-nights/{id}/seating/voters.
- Choose the strategy → Build tables, POST /api/game-nights/{id}/seating/build.
- Tick the games that run → Build tables, PUT /api/game-nights/{id}/seating/games-that-run.
- Seat, move or unseat a person → Build tables, PUT /api/game-nights/{id}/seating/draft.
- Save the draft and publish → Build tables, POST /api/game-nights/{id}/seating/publish.

### Host

- None. A host is seated at their own table when their game runs.

### Attendee

- None until tables are published; then the tables on the club link (/n/{link}/nights/{nightId}), with no account needed.

## Technical

- **Extension point interface:** ITableBuildingStrategy in GameKnights.Seating.Contracts. Propose returns the draft unchanged.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own. The draft is Seating's data.
- **Projects:** GameKnights.Seating.TableBuilding.ByHand (core). The screen is in GameKnights.Seating.Razor.
- **Status:** built; the default strategy.
