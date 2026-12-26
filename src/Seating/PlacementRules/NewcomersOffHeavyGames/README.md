# NewcomersOffHeavyGames (Seating › PlacementRules)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

A first night at the club at a heavy game nobody warned you about is a poor welcome.

## What it allows

- Organisers keep people new to the club off heavy games they did not choose.
- Organisers set the weight limit.

## How it works

1. A person is new when an organiser has marked them new on the Members screen.
2. The rule blocks a newcomer from a game whose BoardGameGeek weight is at the limit or above, unless they ranked that game themselves, or are on any game and asked for heavy (#113, FR-027), whatever the limit. A game not on BGG given no weight is not blocked, and Build tables hints that it has no weight (FR-012d, T232).
3. A host is never moved from their own game.

---

## Settings

From NewcomersOffHeavyGamesSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| WeightLimit | The BoardGameGeek weight at or above which newcomers are kept off a game they did not rank, unless they are on any game and asked for heavy; from 1 to 5 | 3.0 |

## Journeys

### Organiser

- Turn it on or off, order it and set the weight limit → Policies (/organiser/policies), PUT /api/seating/placement-rules/NewcomersOffHeavyGames/settings; MCP set_placement_rule_settings.
- Mark someone new → Members (/organiser/members), PUT /api/members/{personId}/new; MCP mark_newcomer.

### Host

- None.

### Attendee

- None.

## Technical

- **Extension point interface:** IPlacementRule in GameKnights.Seating.Contracts (hard).
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; it reads the newcomer marks and the games' weights.
- **Projects:** GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames (core).
- **Status:** built.
