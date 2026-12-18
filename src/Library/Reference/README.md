# Reference

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Hosts and players need game details (name, picture, players, expansions) without typing them in. The app must get them from somewhere, and tests must not depend on a live website.

## What choosing it decides

Where game details come from. The deployment chooses, by configuration (`Bgg:UseRecordedStub`).

## How the choices differ

Bgg asks BoardGameGeek, spaced out and retried. Recorded answers from a fixed list, for development and tests.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Bgg](Bgg/README.md) | Reads the BGG XML API, politely spaced and retried. | Built |
| [Recorded](Recorded/README.md) | A recorded list of BGG games, so development and tests never call BGG. | Built |
| Board Game Arena | Game details from Board Game Arena, if it has an API. | Not built |
