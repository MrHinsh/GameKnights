# TableBuilding

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

All automatic strategies consume the shared snapshotted prefer-four soft policy through contracts/registry, not copied algorithm rules. Respect supported/recommended game counts and stronger policies; organiser adjusts any proposal. Compare proposals through approved analyses UI; no namespace/presence test alone proves semantic parity.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Votes have to become tables: which games run and who sits at each. Nothing is scored when people vote; the points and the tables are worked out here, on the Build tables screen, where the organiser decides the games and the seats together (FR-016b, FR-019, FR-021).

## What choosing it decides

How the first draft of a night's tables comes about. The organiser picks a strategy on the Build tables screen; it opens on the night's own strategy, fixed when the night opened, and on By hand when the night has none or names one the club no longer offers. The club's default strategy only reaches nights opened after it is set. Borda and STV are offered. Whatever the strategy, the draft is the organiser's to change by hand before publishing, and each game's points and voters show under every strategy.

## How the choices differ

By hand proposes nothing: the organiser ticks the games that run and seats people. Borda runs the games with the most points and seats people by 1st choice, then 2nd, 3rd and OK. STV fills each table up to its seat limit, passing surplus on as whole people and dropping the weakest game until the rest can run; a voter's OK marks are an equal last choice, their vote split equally across their OK games still running once their ranked games are out. Borda and STV propose a number of games; the organiser can set it and build again.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [ByHand](ByHand/README.md) | The organiser ticks the games that run and seats everyone. | Built (default) |
| [Borda](Borda/README.md) | Runs the games with the most points, then seats people by 1st, 2nd, 3rd choice and OK in rounds. | Built |
| [Stv](Stv/README.md) | Each table fills to its seat limit from people's highest choices still running; surplus moves on as whole people. | Built |
