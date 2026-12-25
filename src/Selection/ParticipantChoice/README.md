# ParticipantChoice

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Ranked-choice content and accessibility remain owned by the option; compact phone picks candidate retains reorder button alternatives, explicit save/cancel, OK/not-for-me and teach answers (built today; #137 removes them). New night guides consume option-provided text; technical source tags stay review-only.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

People should get a seat at a game they want. The club needs a way for them to say what they want. Voting only collects ballots; they are used at table building.

## What choosing it decides

How participants say what they want to play. The night's selection mode chooses (Democracy names RankedChoice).

## How the choices differ

RankedChoice collects an ordered list of picks plus games people would also play. NoChoice would skip voting, for nights where players claim seats.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [RankedChoice](RankedChoice/README.md) | Each participant ranks the games they most want, in order, and ticks others they would play. | Built |
| NoChoice | No vote. | Not built |
