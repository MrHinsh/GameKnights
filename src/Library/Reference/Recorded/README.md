# Recorded (Library › Reference)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Development and tests must not call BGG: it is slow, limited, and needs a token. Recorded answers from a fixed list of BGG games and expansions instead.

## What it allows

- Developers search and nominate games with no BGG token.
- Tests get the same game details every time.

## How it works

1. A host searches for a game.
2. Recorded looks in its fixed list of recorded games, plus any games the seed scenario file lists (`Seed:Club` = Sheet).
3. It returns the matching details, just as Bgg would.

---

## Settings

From configuration:

| Setting | What it changes | Default |
| --- | --- | --- |
| `Bgg:UseRecordedStub` | Uses this strategy instead of Bgg | true |

## Journeys

### Organiser

- None.

### Host

- Find a recorded game → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; the separate page is to be removed by T231).

### Attendee

- See recorded game details → the Night page (`/n/{link}/nights/{nightId}`). Works without an account.

## Technical

- **Extension point interface:** `IGameReference` in `GameKnights.Library.Contracts`.
- **Phases:** none.
- **Messages:** none.
- **Data:** none; the list is in the code.
- **Projects:** `GameKnights.Games.Reference.Recorded` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
