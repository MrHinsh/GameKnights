# PlacementRules

Design: the Policies page has no board in [the design canvas](../../../docs/design-canvas/README.md) yet; it is not built or changed until Martin approves one.

## Why it exists

Some seats should not happen, or are better than others, whatever strategy builds the tables: two people who should not share a table, a newcomer at a heavy game they did not choose, or someone who needs a teach at a table whose host will not teach. Placement rules hold these once, on top of every table building strategy, so no strategy has its own copy (FR-043 to FR-046a).

## What choosing it decides

Which rules apply to a night's seating, and in what order. Each rule is hard (strategies never break it) or soft (a preference). The organiser turns rules on or off and orders them on the Placement rules page (/organiser/placement-rules), can change the list for one night, and can override any rule on any seat: the seat keeps its warning and the audit trail names the rule. Decided 2026-12-10: placement rules are renamed Policies, grouped on the page by the feature they come from, showing only those for configured things, as Club policies and Night and series policies that take the club's default but may differ (task T222).

## How the choices differ

Hard rules keep a strategy from a seat: Borda tries the person's next choice, STV's backers skip it. Soft rules order a contested seat: earlier rules in the organiser's order weigh more. A strategy's proposal lists what it could not satisfy, with the rule and its reason. On the Build tables screen each seat shows its warnings (hard) and hints (soft).

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [KeepApart](KeepApart/README.md) | Two people the organisers have paired are never seated at the same table. | Built (hard) |
| [NewcomersOffHeavyGames](NewcomersOffHeavyGames/README.md) | A newcomer is not seated at a game at or above the weight limit unless they ranked it. | Built (hard) |
| [NewcomersAtTeachingTables](NewcomersAtTeachingTables/README.md) | Prefers a newcomer at a table whose host is willing to teach. | Built (soft) |
| [NeedsATeachAtTeachingTables](NeedsATeachAtTeachingTables/README.md) | Prefers someone who said Needs a teach at a table of that game whose host will teach. | Built (soft) |
| Fairness | People who missed their top choices recently get priority for a contested seat. | Not built (feature 002) |
