# NewcomersOffHeavyGames (Seating › PlacementRules)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

A first night at the club at a heavy game nobody warned you about is a poor welcome.

## What it allows

- Organisers prefer to seat people new to the club away from heavy games they did not choose. It never keeps anyone from a seat.
- Organisers set the weight limit.

## How it works

1. A person is new for their first nights (three by default), or when an organiser has marked them new on Members.
2. The rule avoids seating a newcomer at a game whose BoardGameGeek weight is at the limit or above (`Avoid`), unless they ranked it, or are on any game and said heavy, whatever the limit. A game with no weight is not avoided, and Build tables hints that it has no weight.
3. A host is never moved from their own game.

---

## Settings

From NewcomersOffHeavyGamesSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| WeightLimit | The BoardGameGeek weight at or above which the rule avoids seating newcomers at a game they did not rank, unless they are on any game and said heavy; from 1 to 5 | 3.0 |

## Journeys

### Organiser

- Turn it on or off, order it and set the weight limit → Policies (/organiser/policies), PUT /api/seating/placement-rules/NewcomersOffHeavyGames/settings; MCP set_placement_rule_settings.
- Mark someone new → Members (/organiser/members), PUT /api/members/{personId}/new; MCP mark_newcomer.

### Host

- None.

### Attendee

- None.

## Technical

- **Extension point interface:** IPlacementRule in GameKnights.Seating.Contracts (soft).
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; it reads the newcomer marks and the games' weights.
- **Projects:** GameKnights.Seating.PlacementRules.NewcomersOffHeavyGames (core).
