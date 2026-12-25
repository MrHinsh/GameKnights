# Demand vs seats (Seating › Analyses)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

The proposed analyses panel compares each proposal against the same captured ballots/game ranges/policies, including target-four as a soft preference. Human surface is approval-gated; API/MCP availability alone is not completed acceptance.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

An organiser choosing between drafts wants to see at a glance which games more people want than the draft seats, and which wanted games are not running at all.

## What it allows

- Organisers see, for each offered game, how many ranked it 1st, 2nd and 3rd or ticked OK, against the seats each draft gives it.
- A game with more 1st choices than seats, or wanted 1st and not running, is marked.

## How it works

1. For each offered game: the count of 1st, 2nd and 3rd places and of OK ticks (not counting someone who also ranked it).
2. The seats the draft gives it: each of its tables' maximum players, less the host.
3. Games are listed by points, then by how many ranked them.
4. It only reports; it never changes the tables.

---

## Settings

From DemandVsSeatsSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | DemandVsSeatsSettings has no settings of its own | — |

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
- **Data:** none of its own; it reads the night's nominations, ballots and the draft.
- **Projects:** GameKnights.Seating.Analyses.DemandVsSeats (core).
- **Status:** built for the API and MCP (FR-041, T109); the Build tables screen is held until its board is approved.
