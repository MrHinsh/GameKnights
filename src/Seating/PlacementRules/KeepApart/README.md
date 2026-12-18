# KeepApart (Seating › PlacementRules)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Some people should not share a table. Organisers keep a private list of pairs, and table building never seats a pair together.

## What it allows

- Organisers add and remove pairs on the Policies page; only organisers ever see them.
- Borda and STV never seat a pair together; an organiser still can, by hand, and the seat shows a warning.

## How it works

1. Organisers add a pair of two different people; the same pair twice, or one person twice, is refused.
2. When a strategy considers a seat, the rule blocks it if the other person of a pair is already at that table, or hosts it.
3. Organisers see that the person is kept apart from someone at the table; anyone else only ever sees a neutral reason that names no one.

---

## Settings

From KeepApartSettings:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | The rule's data is its list of pairs | — |

## Journeys

### Organiser

- Turn Keep-apart pairs on or off and order it → Policies (/organiser/placement-rules), GET · PUT /api/seating/placement-rules; MCP get_placement_rules, set_placement_rules.
- Add or remove a pair → Policies, GET · POST /api/seating/placement-rules/KeepApart/pairs, DELETE …/pairs/{pairId}; MCP list_keep_apart_pairs, add_keep_apart_pair, remove_keep_apart_pair.
- See each seat's warning, and seat a pair together anyway → Build tables (/organiser/build-tables); the audit trail names the rule.

### Host

- None.

### Attendee

- None. No one but organisers sees a pair or a reason that names one.

## Technical

- **Extension point interface:** IPlacementRule in GameKnights.Seating.Contracts (hard).
- **Phases:** none.
- **Messages:** none.
- **Data:** the pairs, stored by Seating under rule:KeepApart:data in its PlacementSetting table; they follow a person who is merged (PeopleMerged).
- **Projects:** GameKnights.Seating.PlacementRules.KeepApart (core).
- **Status:** built. The admin list is a section of the Policies page rather than a page of its own.
