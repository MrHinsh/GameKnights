# SignalR (SharedKernel › LiveUpdates)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Hosts and organisers want to see votes come in without reloading the page. SignalR pushes each change to the pages that are open.

## What it allows

- Anyone on the Night page or Sheet view sees live vote counts, and there and on Nights sees a phase open or close.

## How it works

1. Someone saves their picks.
2. The app publishes the new counts under the night's topic. It does the same when anything else those pages show changes, such as who is coming, a phase or the published tables.
3. SignalR sends them to browsers watching that topic (`/hubs/votes`), and to pages drawn on the server.

With #45, not built yet: `/hubs/votes` gets ranked counts only. A saved ballot (`BallotSaved`) and a night that has changed in another way (`NightOutOfDate`) go to pages inside the app alone (`PublishToPagesAsync`), because anyone can listen to the hub.

---

## Settings

| Setting | What it changes | Default |
| --- | --- | --- |
| None | It has no settings | — |

## Journeys

### Organiser

- See live counts → the Night page (`/n/{link}/nights/{nightId}`). Organise does not update live yet.

### Host

- See live counts → the Night page (`/n/{link}/nights/{nightId}`).

### Attendee

- See live counts → the Night page (`/n/{link}/nights/{nightId}`). Works without an account.

## Technical

- **Extension point interface:** `ILiveUpdates` in `GameKnights.SharedKernel`.
- **Phases:** none.
- **Messages:** none.
- **Data:** none.
- **Projects:** `GameKnights.SharedKernel.LiveUpdates.SignalR` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
