# Manual (Seating › Allocators)

## Why it exists

Organisers know their members: who is new, who should not sit together, who wants to learn a game. Manual leaves the seating to them, as in the sheet, but gives them a table for each game to start from.

## What it allows

- Organisers seat, move and unseat people.
- Organisers change a table's host and player limits.
- Hosts are always seated at their own table.

## How it works

1. Each game that runs gets a table, with its host already seated.
2. The organiser seats each person at a table.
3. A person holds at most one seat, and no table goes over its maximum.
4. If the games that run change, seats at tables whose game and host still run are kept.

This code becomes the By hand table building strategy in `Seating/TableBuilding/ByHand/` (task T133 in specs/001-first-slice/tasks.md).

---

## Settings

From `ManualSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | `ManualSettings` has no settings | — |

## Journeys

### Organiser

- Seat, move or unseat a person → Build tables (`/organiser/build-tables`).
- Change a table's host and player limits → Build tables (`/organiser/build-tables`).
- Seat people by assistant → MCP (not built).

### Host

- None. A host is seated at their own table automatically.

### Attendee

- None until tables are published; then the tables on the club link (`/n/{link}/nights/{nightId}`), with no account needed.

## Technical

- **Extension point interface:** `IAllocator` in `GameKnights.Seating.Contracts`. `LayOut`, `Seat`, `Unseat` and `OverrideTable` change the draft.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own. The draft is Seating's data.
- **Projects:** `GameKnights.Seating.Allocators.Manual` (core). No `.Razor` or `.Mcp` project.
- **Status:** built; becoming By hand.
