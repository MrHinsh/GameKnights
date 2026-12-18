# Open host call (Selection › HostSelection)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Shown to people as "Open host call" since 2026-12-10 (task T219). The code, folder and the strategy's API name are still `Volunteer`; whether they are renamed is open (NM-27).

Decided 2026-12-10: this strategy is renamed **Open host call** at every layer (task T219; plan.md, NM-27): this folder moves to `src/Selection/HostSelection/OpenHostCall/`, its projects to `GameKnights.Selection.HostSelection.OpenHostCall` and `.Razor`, its classes follow, the strategy id is `open-host-call` in the API and MCP, and a data migration renames stored nights holding `Volunteer`. Also decided 2026-12-10: adding your name and clicking "Host games" makes you a host, and then you pick games, so host selection and game offering stay two stages; the phases (Host call, then Voting) are declared by the selection mode, not by this strategy (NM-21, task T102). Nominating a game signs the host up for the night (task T216).

## Why it exists

A night needs hosts who bring and run games. At SSBG, anyone who wants to host simply puts their name down. Open host call keeps that: members choose to host, and nobody is drafted.

## What it allows

- Members nominate games, and so host, while the host call is open, with or without an account: a name-only member nominates through the club's link.
- Organisers add a host at any time, even after the host call closes.
- Whoever offers a game that runs hosts its table.

## How it works

1. The game night opens, and so does the host call.
2. A member presses "Host games" on the Night page (signed in, or from the club's link) and offers a game. That makes them a host.
3. The host call closes on the club's deadline. Members can no longer offer games.
4. An organiser can still add a host after that.

---

## Settings

From `VolunteerSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| None | `VolunteerSettings` has no settings yet | — |

## Journeys

### Organiser

- Add a host after the host call → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; the separate page is to be removed by T231), allowed for organisers at any time.
- Add a host by assistant → MCP (not built).

### Host

- Nominate games to host → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; the separate page is to be removed by T231), signed in or with no account from the club's link, searching BGG by name or link.
- Be reminded that nominations are open → the "nominations open" email.

### Attendee

- Nominate games for any upcoming night, which is what makes a person a host (there is no "offer to host" step in Democracy, decided 2026-12-09) → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; the separate page is to be removed by T231), on the club's link. Works without an account; the browser remembers the name given on the link.

## Technical

- **Extension point interface:** `IHostSelectionPolicy` in `GameKnights.Selection.Contracts`. `MayHost` refuses people the club doesn't know as members (`members-only`: an account that hasn't joined; name-only members count as members) and, for anyone but an organiser, a closed host call (`host-call-closed`).
- **Phases:** Host call: opens when the game night opens and closes on the club's host-call deadline.
- **Messages:** declares "nominations open" (`NominationsOpen`) for the phase it runs (in Democracy, the host call), with its wording, its "Nominate games" link and its row on My messages (`Messages`, #114). Notifications sends it.
- **Data:** none of its own. Nominations are Selection's data.
- **Projects:** `GameKnights.Selection.HostSelection.Volunteer` (core) and `GameKnights.Selection.HostSelection.Volunteer.Razor` (as built the `/host-call` page and the link's `/n/{link}/nights/{nightId}/host` page, to be removed by T231 in favour of "Host games" on the Night page; they show the night's game offering strategy in its "Offer games" area). No `.Mcp` project.
- **Status:** built.
