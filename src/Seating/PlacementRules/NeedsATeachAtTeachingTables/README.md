# NeedsATeachAtTeachingTables (Seating › PlacementRules)

This rule is built today; #137 removes it: teaching becomes only the host's tutorial link, and changes no seats.

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Someone who says they need a teach should sit where the host will give one.

## What it allows

- When there is a choice, people who said Needs a teach for a game are seated at a table of that game whose host is willing to teach.

## How it works

1. The rule reads the voter's teach answer on their ballot (FR-016d).
2. It prefers a person who said Needs a teach for the game at a table of that game whose nomination says Willing to teach.
3. A preference only: nobody is kept off a table by it.

Decided 2026-12-10 (task T221): this is "table teach". The club's policies set whether it is on or off by default, and each host can override it for their own table, with `PUT /api/game-nights/{id}/nominations/{nid}/table-teach` and the `set_table_teach` tool (decided 2026-12-10, built: at that table the teaching policies follow the host's switch). Placement rules are now called Policies (task T222).

---

## Settings

From NeedsATeachAtTeachingTablesSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | No settings or data of its own | — |

## Journeys

### Organiser

- Turn it on or off and order it → Policies (/organiser/policies), PUT /api/seating/placement-rules; MCP set_placement_rules.

### Host

- Say Willing to teach on a nomination → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; there is no separate page); MCP set_nomination_teaching.

### Attendee

- Say Needs a teach or Knows the game for each game on their picks → the picks screen on the club link; MCP set_teach_answers.

## Technical

- **Extension point interface:** IPlacementRule in GameKnights.Seating.Contracts (soft).
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; it reads the ballots' teach answers.
- **Projects:** GameKnights.Seating.PlacementRules.NeedsATeachAtTeachingTables (core).
- **Status:** built.
