# NewcomersAtTeachingTables (Seating › PlacementRules)

## Why it exists

People new to the club enjoy a game more when its host teaches it.

## What it allows

- When there is a choice, newcomers are seated where the host said Willing to teach.

## How it works

1. The rule prefers a newcomer at a table whose nomination says Willing to teach.
2. It leaves alone a newcomer who answered for the game: Knows the game needs no teach, and Needs a teach is for Players who need a teach at teaching tables to prefer, so the two rules count once on one seat.
3. A preference only: nobody is kept off a table by it.

---

## Settings

From NewcomersAtTeachingTablesSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | No settings of its own | — |

## Journeys

### Organiser

- Turn it on or off and order it → Placement rules (/organiser/placement-rules), PUT /api/seating/placement-rules; MCP set_placement_rules.

### Host

- Say Willing to teach on a nomination → the night's page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; the separate page is to be removed by T231); MCP set_nomination_teaching.

### Attendee

- None.

## Technical

- **Extension point interface:** IPlacementRule in GameKnights.Seating.Contracts (soft).
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own.
- **Projects:** GameKnights.Seating.PlacementRules.NewcomersAtTeachingTables (core).
- **Status:** built.
