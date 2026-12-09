# Volunteer (Selection › HostSelection)

## Why it exists

A night needs hosts who bring and teach games. At SSBG, anyone who wants to host simply puts their name down. Volunteer keeps that: members choose to host, and nobody is drafted.

## What it allows

- Members volunteer to host while the host call is open.
- Organisers add a host at any time, even after the host call closes.
- Whoever offers a game that runs hosts its table.

## How it works

1. The game night opens, and so does the host call.
2. A member opens Nominate games and offers a game. That makes them a host.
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

- Add a host after the host call → Nominate games (`/host-call`), allowed for organisers at any time.
- Add a host by assistant → MCP (not built).

### Host

- Volunteer by offering games → Nominate games (`/host-call`).
- Be reminded that nominations are open → the "nominations open" email.

### Attendee

- None. Hosting needs a member's sign-in today: the open link does not offer the host call yet.

## Technical

- **Slot interface:** `IHostSelectionPolicy` in `GameKnights.Selection.Contracts`. `MayHost` refuses non-members (`members-only`) and, for anyone but an organiser, a closed host call (`host-call-closed`).
- **Phases:** Host call: opens when the game night opens and closes on the club's host-call deadline.
- **Messages:** none of its own. Notifications sends "nominations open" (`NominationsOpen`).
- **Data:** none of its own. Nominations are Selection's data.
- **Projects:** `GameKnights.Selection.HostSelection.Volunteer` (core) and `GameKnights.Selection.HostSelection.Volunteer.Razor` (the `/host-call` page, which shows the night's game offering strategy in its "Offer games" area). No `.Mcp` project.
- **Status:** built.
