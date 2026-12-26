# PlacementRules

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Policy order/settings freeze for the night; later club changes do not reorder it. Prefer-four is an approved new configurable soft policy, not implemented by the existing average-table-size estimate. Other stronger policies and supported/recommended player counts win; manual adjustments retain final say. Keep-apart names remain organiser-only in expanded audit details.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

Design: the Policies page is [board 18](../../../docs/design-canvas/seating/core/Policies.html), approved 2026-12-10, with the later decisions in [the design canvas](../../../docs/design-canvas/README.md).

## Why it exists

Some seats should not happen, or are better than others, whatever strategy builds the tables: two people who should not share a table, a newcomer at a heavy game they did not choose, or someone who needs a teach at a table whose host will not teach (built today; #137 removes it). Placement rules hold these once, on top of every table building strategy, so no strategy has its own copy (FR-043 to FR-046a).

## What choosing it decides

Which rules apply to a night's seating, and in what order. Each rule is hard (strategies never break it) or soft (a preference). The organiser turns rules on or off and orders them on the Policies page (/organiser/policies), can change the list for one night, and can override any rule on any seat: the seat keeps its warning and the audit trail names the rule. Built 2026-12-10 (task T222, NM-16): people see them as **Policies**. The page (at `/organiser/policies` since #101, the old `/organiser/placement-rules` address redirecting there; tool and code names are not renamed, an open decision) groups them under the feature they belong to: Keep-apart pairs, Newcomers and Teaching (built today; #137 removes the Teaching group with its policy, and Newcomers at teaching tables from the Newcomers group). Only policies for features the club has set up are listed (Newcomers once the club counts newcomer nights or someone is marked new), and any policy that is on; policies not built yet (Fairness) are not listed. There are three levels: the club's policies; a series' own list, or the club's when it has none; and a night's own list, or else its series' (or the club's) as it is now. When a night opens it freezes its series' (or the club's) list as it is then, with each policy's settings, as its own (`RecordNightSeries`, through `NightPolicyFreezing.Writes`, which stores the list `PolicyLevels.FreezeNight` freezes), so a later change to the club or a series reaches only nights not yet open; an organiser can still change an open night's own list, and a night that differs keeps it until "Use the club's policies" on Build tables. Nights opened before freezing are given their list once, at start-up, by the upgrade step `FreezeOpenNightPolicies` (#55). Each kept draft stores the keep-apart pairs and newcomers it was built with (`SeatingSnapshot.RuleData`), so later edits to pairs, newcomer marks or the newcomer-nights limit never change it; merges repoint that data and undo restores it. The series level is in Seating (`GetSeriesAsync`, `SetSeriesAsync`, `PolicyLevels`); its operations and tools are decided, not built: `GET · PUT /api/series/{id}/policies`, `GET · PUT /api/game-nights/{id}/policies`, and `get_policies` and `set_policies` with a scope of club, series or night. A series or night turns policies on or off and changes their settings; the order is the club's. Groups shown: Keep apart always; Newcomers when NewcomerNights is 1 or more; Teaching when any series uses a teaching choice (until #137); any policy that is on. "Manage pairs (n)" expands in place; pairs save at once. Policy changes wait for the shared save bar (board S1): it docks once something changes, counts the changes (moving one policy is one change), and offers Cancel and Save; leaving with unsaved changes asks "Leave without saving?".

## How the choices differ

Hard rules keep a strategy from a seat: Borda tries the person's next choice, STV's backers skip it. Soft rules order a contested seat: earlier rules in the organiser's order weigh more. A strategy's proposal lists what it could not satisfy, with the rule and its reason. On the Build tables screen each seat shows its warnings (hard) and hints (soft).

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [KeepApart](KeepApart/README.md) | Two people the organisers have paired are never seated at the same table. | Built (hard) |
| [NewcomersOffHeavyGames](NewcomersOffHeavyGames/README.md) | A newcomer is not seated at a game at or above the weight limit unless they ranked it or asked for heavy. | Built (hard) |
| [NewcomersAtTeachingTables](NewcomersAtTeachingTables/README.md) | Prefers a newcomer at a table whose host is willing to teach. | Built (soft); #137 removes it |
| [NeedsATeachAtTeachingTables](NeedsATeachAtTeachingTables/README.md) | Prefers someone who said Needs a teach at a table of that game whose host will teach. | Built (soft); #137 removes it |
| Fairness | People who missed their top choices recently get priority for a contested seat. | Not built (feature 002) |
