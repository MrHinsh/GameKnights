# PlacementRules

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Design: the Policies page is [board 18](../../../docs/design-canvas/seating/core/Policies.html).

## Why it exists

Some seats should not happen, or are better than others, whatever strategy builds the tables: two people who should not share a table, or a newcomer at a heavy game they did not choose. Placement rules hold these once, on top of every table building strategy, so no strategy has its own copy.

## What choosing it decides

Which rules apply to a night's seating, and in what order. Each rule is hard (strategies never break it) or soft (a preference). The organiser turns rules on or off and orders them on the Policies page (/organiser/policies), can change the list for one night, and can override any rule on any seat: the seat keeps its warning and the audit trail names the rule. People see them as **Policies**. The page has four groups: Keep apart, Stronger preference, Table size and Policy order; the old address `/organiser/placement-rules` redirects there. There are three levels: the club's policies; a series' own list, or the club's when it has none; and a night's own list, or else its series' (or the club's) as it is now. When a night opens it freezes its series' (or the club's) list as it is then, with each policy's settings, as its own (`RecordNightSeries`, through `NightPolicyFreezing.Writes`, which stores the list `PolicyLevels.FreezeNight` freezes), so a later change to the club or a series reaches only nights not yet open; an organiser can still change an open night's own list, and a night that differs keeps it until "Use the club's policies" on Build tables. Nights opened before freezing are given their list once, at start-up, by the upgrade step `FreezeOpenNightPolicies`. Each kept draft stores the keep-apart pairs and newcomers it was built with (`SeatingSnapshot.RuleData`), so later edits to pairs, newcomer marks or the newcomer-nights limit never change it; merges repoint that data and undo restores it. The series level is in Seating (`GetSeriesAsync`, `SetSeriesAsync`, `PolicyLevels`); its operations and tools are `GET · PUT /api/series/{id}/policies`, `GET · PUT /api/game-nights/{id}/policies`, and `get_policies` and `set_policies` with a scope of club, series or night. A series or night turns policies on or off and changes their settings; the order is the club's. "Manage pairs (n)" expands in place; pairs save at once. Policy changes wait for the shared save bar (board S1): it docks once something changes, counts the changes (moving one policy is one change), and offers Cancel and Save; leaving with unsaved changes asks "Leave without saving?".

## How the choices differ

Hard rules keep a strategy from a seat: Borda tries the person's next choice, STV's backers skip it. A soft rule prefers a seat or is against it, by its place in the organiser's order: earlier rules weigh more. STV follows soft rules when it seats someone at a game they marked OK. Newcomers off heavy games answers `Avoid` for a seat it is against. A strategy's proposal lists what it could not satisfy, with the rule and its reason. On the Build tables screen each seat shows its warnings (hard) and hints (soft).

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [KeepApart](KeepApart/README.md) | Two people the organisers have paired are never seated at the same table. | Hard |
| [NewcomersOffHeavyGames](NewcomersOffHeavyGames/README.md) | Avoids seating a newcomer at a game at or above the weight limit unless they ranked it, or are on any game and said heavy. | Soft |
| Prefer tables of at least N | Prefers tables of at least N people, the host counted once. Off unless the club turns it on. | Soft |
| [NewcomersAtTeachingTables](NewcomersAtTeachingTables/README.md) | Prefers a newcomer at a table whose host is willing to teach. | Soft |
| [NeedsATeachAtTeachingTables](NeedsATeachAtTeachingTables/README.md) | Prefers someone who said Needs a teach at a table of that game whose host will teach. | Soft |

Prefer tables of at least N is `PreferTablesOfAtLeast`, with one setting, `minimumPlayers`: a whole number of 2 or more, 4 by default. The rules are listed in their starting order.
