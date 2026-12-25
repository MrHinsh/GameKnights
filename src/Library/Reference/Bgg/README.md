# Bgg (Library › Reference)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Hosts and players need a game's name, picture, player count and expansions without typing them in. BoardGameGeek (BGG) already has them. Bgg reads them from BGG's XML API, politely, so the club stays within BGG's terms.

## What it allows

- Hosts find a game by name or BGG link when they nominate it. A game that isn't on BGG can be nominated too (FR-012d, T232): the host enters a name, players and playing time, with weight, link and picture optional; it has no BGG id, so the BGG refresh skips it (NM-28, decided 2026-12-10).
- Hosts see a game's expansions and BGG's player range.
- Members see game details on the Night page and My picks. A game's types show on My picks and Collection, and on the Night page they are a filter; they are read from the subdomain ranks of the BGG thing (`stats=1`, ranks with `type="family"`) (FR-013, T248).

## How it works

1. A host searches for a game.
2. Bgg asks BGG's XML API, waiting at least the minimum interval between calls.
3. If BGG asks it to wait, it retries a few times.
4. BGG's search gives names only, so the details of the first 10 hits not yet cached come from one batched `thing` call (comma-separated ids). Each hit shows as a game card under the game's primary name: BGG's search can match an alternate name, such as "5211: Azul".
5. The details are kept in the game cache, so BGG is not asked again for the same game.

---

## Settings

From configuration (the `Bgg` section):

| Setting | What it changes | Default |
| --- | --- | --- |
| `Bgg:BaseUrl` | Where BGG's XML API is | `https://boardgamegeek.com/xmlapi2/` |
| `Bgg:Token` | The deployment's BGG application token | none |
| `Bgg:MinimumInterval` | The shortest gap between calls to BGG | 5 seconds |
| `Bgg:Retries` | How many times to retry when BGG asks to wait | 4 |
| `Bgg:RetryDelay` | How long to wait before a retry | 5 seconds |
| `Bgg:UseRecordedStub` | Set to false to use this strategy instead of Recorded | true |

## Journeys

### Organiser

- None.

### Host

- Find a game by name or BGG link → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; there is no separate page).

### Attendee

- See game details → the Night page (`/n/{link}/nights/{nightId}`). Works without an account.
- Find a game to nominate by name or BGG link → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; there is no separate page), from the club's link. Works without an account.

## Technical

- **Extension point interface:** `IGameReference` in `GameKnights.Library.Contracts`.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; the game cache is Library's data.
- **Projects:** `GameKnights.Games.Reference.Bgg` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
