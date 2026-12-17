# Forecast tables (Seating › Analyses)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

The proposed comparison surface uses actual night snapshot and clearly labels forecast versus adopted/published results. Target four is a preference, not guaranteed table count. Human visuals await approval; preserve owning analysis strategy boundary.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Before every vote is in, an organiser wants to know what the tables would look like on the votes so far, and how a draft differs from that.

## What it allows

- Organisers see the tables the night's strategy (Borda or STV) builds on the ballots so far, each beside what the draft does with that game.
- Tables below their minimum, and how many are left unseated, are marked.

## How it works

1. The night's table building strategy runs on the ballots so far, with the night's seed and number of games, as a build would; nothing is kept.
2. Each forecast table lists its seats against the game's player limits and the seats the draft gives that game.
3. With By hand as the night's strategy there is nothing to forecast.
4. It only reports; it never changes the tables.

---

## Settings

From ForecastTablesSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | ForecastTablesSettings has no settings of its own | — |

## Journeys

### Organiser

- Compare drafts → GET /api/game-nights/{id}/seating/analyses, MCP tool get_table_analyses. No screen yet: Build tables shows the analyses once their design board is approved.

### Host

- None.

### Attendee

- None.

## Technical

- **Extension point interface:** ITableAnalysis in GameKnights.Seating.Contracts.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; the forecast is worked out each time it is asked for.
- **Projects:** GameKnights.Seating.Analyses.ForecastTables (core).
- **Status:** built for the API and MCP (FR-041, T109); the Build tables screen is held until its board is approved.
