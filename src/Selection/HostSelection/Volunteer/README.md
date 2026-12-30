# Open host call (Selection › HostSelection)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

The code, the folder and the strategy's API name are `Volunteer`. Nominating a game makes a person a host and signs them up for the night. The phases (Host call, then Voting) are declared by the selection mode, not by this strategy.

## Why it exists

A night needs hosts who bring and run games. At SSBG, anyone who wants to host simply puts their name down. Open host call keeps that: members choose to host, and nobody is drafted.

## What it allows

- Members nominate games, and so host, while the host call is open, with or without an account: a name-only member nominates through the club's link.
- Organisers add a host at any time, even after the host call closes.
- Whoever nominates a game that runs hosts its table.

## How it works

1. The game night opens, and so does the host call.
2. A member presses "Host games" on the Night page (signed in, or from the club's link) and nominates a game. That makes them a host.
3. The host call closes on the club's deadline. After that members can't nominate games.
4. An organiser can still add a host after that.

---

## Settings

From `VolunteerSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | `VolunteerSettings` has no settings | — |

## Journeys

### Organiser

- Add a host after the host call → the Night page (`/n/{link}/nights/{nightId}`), with "Host games", allowed for organisers at any time.
- Add a host by assistant → `nominate_for_member`.

### Host

- Nominate games to host → the Night page (`/n/{link}/nights/{nightId}`), with "Host games", signed in or with no account from the club's link, searching BGG by name or link.
- Be reminded that offering is open → the "offering opens" email.

### Attendee

- Nominate games for any upcoming night, which is what makes a person a host (there is no "offer to host" step in Democracy) → the Night page (`/n/{link}/nights/{nightId}`), with "Host games", on the club's link. Works without an account; the browser remembers the name given on the link.

## Technical

- **Extension point interface:** `IHostSelectionPolicy` in `GameKnights.Selection.Contracts`. `MayHost` refuses people the club doesn't know as members (`members-only`: someone signed in who is not a member; name-only members count as members) and, for anyone but an organiser, a closed host call (`host-call-closed`).
- **Phases:** Host call: opens when the game night opens and closes on the club's host-call deadline.
- **Messages:** declares "offering opens" (`NominationsOpen`) for the phase it runs (in Democracy, the host call), with its wording, its "Nominate games" link and its row on My messages (`Messages`). Notifications sends it.
- **Data:** none of its own. Nominations are Selection's data.
- **Projects:** `GameKnights.Selection.HostSelection.Volunteer` (core) and `GameKnights.Selection.HostSelection.Volunteer.Razor` (`/host-call` and `/n/{link}/nights/{nightId}/host`, which only open the night's page with "Host games" shown). No `.Mcp` project.
