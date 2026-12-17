# SignalR (SharedKernel › LiveUpdates)

## Why it exists

Hosts and organisers want to see votes come in without reloading the page. SignalR pushes each change to the pages that are open.

## What it allows

- Anyone on the Night page sees live vote counts.

## How it works

1. Someone saves their picks.
2. The app publishes the new counts under the night's topic.
3. SignalR sends them to browsers watching that topic (`/hubs/votes`), and to pages drawn on the server.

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
