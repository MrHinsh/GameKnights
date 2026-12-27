# Democracy (Selection › Modes)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Reminder defaults are12h/5h/1h, Email+Browser subject to preferences, configurable/snapshotted and absent for manual closes. Its phase/guidance contributions belong to this mode contract rather than central hardcoded construction. This amendment does not claim existing code already satisfies the seams.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

SSBG has always run its nights this way in a shared Google Sheet: hosts put games forward, everyone votes, and the most wanted games run. Democracy keeps that weekly pattern, so members do in the app what they already did in the sheet. It is the club's default selection mode.

## What it allows

- Organisers run a night the way the club already knows, with no set-up beyond the club's settings.
- Hosts nominate the games they will bring, through an open host call.
- Participants rank the games they want to play. The votes show the organiser which games are wanted most; table building uses them.

## How it works

1. The game night opens and the host call starts.
2. Members nominate the games they will bring, which makes them hosts (an open host call).
3. The host call closes and voting opens.
4. Participants rank the games they want to play and tick others they would play, or say they will play any game (#113). A night with an attendee limit keeps a waiting list once it is full; while the host call or voting is open, the first person waiting gets the next free place.
5. Voting closes. Nothing is scored here: the votes go to Seating as they are.
6. The organiser builds the tables, by hand or with a strategy that reads the votes ([table building](../../../Seating/TableBuilding/README.md)), checks the draft and publishes them.

---

## Settings

From `DemocracySettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| `HostSelection` | The host selection strategy the night uses | Volunteer |
| `GameOffering` | The game offering strategy the night uses | HostPicks |
| `ParticipantChoice` | The participant choice strategy the night uses | RankedChoice |

The club picks the mode by name in Selection's `ClubSelectionDefaults` (#117); a night given a mode of its own, or its series', uses that one. Either way the night keeps it in its settings snapshot from when it opens.

## Journeys

### Organiser

- Choose the mode for the club → Club settings (`/organiser/club`), "Selection mode"; `set_club_defaults`.
- Watch nominations and votes → Organise (`/organiser`).
- Build and publish tables → Build tables (`/organiser/build-tables`).
- Set up a night by assistant → `create_series`, `create_one_off_night`.

### Host

- Nominate games → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; there is no separate page), from the Volunteer and HostPicks strategies.

### Attendee

- Sign up for any upcoming night by picking games (one act; there is no registration phase, decided 2026-12-09), nominate games (which makes a person a host) and rank games → the club's link (`/n/{link}`), from the Volunteer, HostPicks and RankedChoice strategies. Works without an account.
- See the published tables → the club link, on the night (`/n/{link}/nights/{nightId}`). Works without an account.

## Technical

- **Extension point interface:** `ISelectionMode` in `GameKnights.Selection.Contracts`. `Stages` names the strategy for each stage; `Phases` lists the night's phases in order, each with its purpose. `PicksFillInOrder` is true: My picks' Pick button puts a game in the next place.
- **Phases:** declared here (`Phases`): `HostCall`, run by host selection, then `Voting`, run by participant choice. Selection sets up a night's phases from this list and takes no other phase name; the ids are the stored values and the names on the API and MCP, so they never change (#114). Their times come from the night's phase schedule.
- **Messages:** none of its own: each phase's messages are declared by the strategy that runs it (Volunteer: nominations open; RankedChoice: voting open and its three "closes soon" reminders).
- **Data:** none of its own.
- **Projects:** `GameKnights.Selection.Modes.Democracy` (core) and `GameKnights.Selection.Modes.Democracy.Razor` (Sheet view, #113; built). No `.Mcp` project.
- **Status:** built.

Where the night presentation is decided: `NightViewer` (`GameKnights.Api/Screens`) finds who is asking (sign-in, or the name the club-link cookie remembers, read directly or sealed by the web host for a screen's call), their night presentation (their own choice, else the club night presentation; a `?view=` for one visit is read by the Night page, not the API) and keeps a known person's choice (`PUT /api/me/night-presentation`, `set_my_night_presentation`). `AppFeedbackScreen` there serves the app feedback (`POST /api/app-feedback`, `GET /api/app-feedback`). The screens are in [GameKnights.Selection.Modes.Democracy.Razor](GameKnights.Selection.Modes.Democracy.Razor/README.md).
