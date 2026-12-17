---
purpose: A night's phase list comes from its own selection mode, and each strategy brings its own member messages, so a new mode or strategy needs no edit to Selection's or Notifications' fixed phase list; nothing a member or organiser sees changes.
paths:
  - src/Selection/**
  - src/Notifications/**
  - src/Hosts/**
  - tests/**
  - docs/specs/**
  - README.md
  - specs/114-phases-and-messages/**
---

# Feature Specification: #55 WP2 (#114) — A night's phases and messages come from its own selection mode

**Feature Branch**: `topic/55-wp2-phases-messages` (spec folder `specs/114-phases-and-messages/`)

**Created**: 2026-12-17

**Status**: Draft

**Input**: Issue #114: "The night's phase list (host call, then voting) comes from its selection mode, and each strategy brings its own messages. Selection and Notifications each keep a fixed copy of the phase list today; both copies go. Nothing a member or organiser sees changes."

Source of the approved package and settled questions: `specs/55-architecture-a-night-runs-from-its-own-s/item.md` (Step 2 of its Vertical slice; Q-5 settled: phases keep the names `HostCall` and `Voting` as strings) and `.specify/reviews/options-114.md`.

## Settled questions

- Q-1 settled (a): each strategy owns the messages for the phase it runs, and declares them against "the phase I run" (opened, or reminder n), never against the literal `HostCall` or `Voting` ids. Reason: phase ids belong to the mode; a strategy that names them would tie itself to one mode and bring the fixed list back in another place. Reviewed: options review, `.specify/reviews/options-114.md`.
- Q-2 settled (a): the My messages page (`Channels.razor`) reads its list from what the strategies declare, in this package. Reason: a fixed list on the page is a third copy; leaving it would mean a new strategy's message could be sent but never turned off. A test pins today's order and help text. Reviewed: options review, `.specify/reviews/options-114.md`.

## What the code does today (checked 2026-12-17)

- **Selection's fixed copy**: `enum PhaseKind { HostCall, Voting }` in `src/Selection/GameKnights.Selection/Domain/Phases/Phase.cs:5-9`. `SetUpPhases` (`src/Selection/GameKnights.Selection/Application/SelectionApplication.cs:147-165`) always creates exactly HostCall then Voting for every night, whatever its mode. `PhaseKindDto` (`src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs:6`) mirrors it, and `ToDto`/`ToDomain` (`SelectionApplication.cs:45-47`) map the two by hand. Use cases ask for a phase by kind (`SelectionApplication.cs:193, 280, 331, 402`; `Domain/Votes/Ballot.cs:80`).
- **Stored phases**: `Phase.Kind` is stored as a string of at most 16 characters, unique per night (`src/Selection/GameKnights.Selection/Data/SelectionAdapters.cs:56,61`), so the stored values are already `"HostCall"` and `"Voting"`.
- **The mode**: `ISelectionMode` (`src/Selection/GameKnights.Selection.Contracts/SelectionSlots.cs:24-27`) names the stage strategies only. `Democracy` (`src/Selection/Modes/Democracy/GameKnights.Selection.Modes.Democracy/Democracy.cs:28`) lists `["Host call", "Voting"]` only as description text. The night's mode is already frozen in Selection's `NightSettings.Mode` (`Domain/Settings/NightSettings.cs:17`, taken by `NightSettingsSnapshot`, `SelectionApplication.cs:103-115`).
- **Notifications' fixed copy**: `enum PhaseKind { HostCall, Voting }` in `src/Notifications/GameKnights.Notifications/Domain/Messages.cs:31-36`; `MessageRules.ForPhase` (`Messages.cs:141-147`) maps HostCall to `NominationsOpen`, Voting to `VotingOpen` and Voting's reminders 1-3 to `VotingClosesSoon`/`2`/`3`. `TellMembersPhaseOpened` and `TellMembersPhaseClosingSoon` (`src/Notifications/GameKnights.Notifications/Application/NotificationsApplication.cs:236-256`) translate `PhaseKindDto` into that copy. The message wording, button text and link per kind are fixed in `NotificationsApplication.cs:49-50, 178-183, 201-205`, and the reminder times for the preview read the club's `PhaseSchedule` row named `"Voting"` (`NotificationsApplication.cs:334-337`).
- **The preference list members see**: `src/Notifications/GameKnights.Notifications.Razor/Pages/Me/Channels.razor:128, 260-274` lists the kinds and their help text by hand. Preferences store `MessageKind` names (`Messages.cs:38-72`).

## Outcome

A contributor can add a selection mode with its own phases, or a strategy with its own messages, as a folder, without editing a phase list in Selection or Notifications; every Democracy night runs and messages members exactly as today.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A Democracy night's phases come from Democracy (Priority: P1)

When a night opens, Selection asks the night's mode for its phase list and creates those phases in that order. Democracy declares HostCall then Voting, so every night gets the same phases with the same times as today.

**Why this priority**: It removes Selection's fixed copy, the first half of the outcome.

**Independent Test**: Open a Democracy night with and without a phase schedule; the phases stored, their order, opening and closing times and reminders are identical to today's code. Open, close, extend and reopen each phase through the API and MCP with `HostCall` and `Voting`; results unchanged. A phase name not in the night's mode's list is refused.

**Acceptance Scenarios**:

1. **Given** a club on Democracy, **When** a night opens, **Then** it gets a HostCall phase then a Voting phase, with the times, reminders and follow-on opening it gets today.
2. **Given** an open Democracy night, **When** an organiser closes, opens, extends or reopens `HostCall` or `Voting` (screen, API or MCP), **Then** the result and wording are as today.
3. **Given** an open night, **When** a phase name that is not in its mode's phase list is sent to a phase operation, **Then** it is refused with today's "no such phase" refusal and nothing changes.
4. **Given** a night opened before this change, **When** it is read or changed, **Then** its stored phases work unchanged (no data change).

---

### User Story 2 - Members get the same messages, brought by the strategies (Priority: P1)

Each strategy declares the messages it sends for its phase: the host selection strategy declares "nominations open" for the host call; the participant choice strategy declares "voting open" and the three "voting closes soon" reminders for voting. Notifications sends what the night's strategies declare and keeps no phase list of its own.

**Why this priority**: It removes Notifications' fixed copy, the second half of the outcome.

**Independent Test**: For a Democracy night, raise `PhaseOpened` for each phase and `PhaseClosingSoon` for reminders 1, 2 and 3; the queued messages (kind, recipients, subject, body, button, link, channel) are byte-for-byte today's. A test finds no `PhaseKind` type in the Notifications assemblies.

**Acceptance Scenarios**:

1. **Given** the host call opens, **When** Notifications handles it, **Then** members who want it get "Nominations are open for {day}" exactly as today.
2. **Given** voting opens, **Then** "Voting is open for {day}" goes exactly as today.
3. **Given** voting's 1st, 2nd or 3rd reminder falls due, **Then** the matching "Voting closes …" message goes exactly as today, and the host call sends no reminder.
4. **Given** a member's stored preferences, **When** this change ships, **Then** every stored on/off and browser choice still applies (message kind names unchanged).
5. **Given** the My messages page, **When** a member opens it, **Then** the list, order and help text are as today.

### Edge Cases

- A night whose stored mode is no longer offered: it uses Democracy's phase list, as Selection already falls back to the default mode for its stages.
- A phase event for a phase with no declared message: nothing is sent (today's `_ => null`).
- Two strategies declaring the same message kind: refused at start-up, so one kind has one owner.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `ISelectionMode` MUST declare its ordered phase list, each phase named by a string id. Democracy declares `HostCall` then `Voting`.
- **FR-002**: `SetUpPhases` MUST create the night's phases from its mode's phase list (the mode in the night's `NightSettings`), in order, each opening when the one before closes unless the schedule gives a time, as today. Selection's `PhaseKind` enum is removed; `Phase.Kind` holds the phase id string (the stored column already holds these strings, so no migration).
- **FR-003**: Phase operations (`CloseAsync`, `OpenAsync`, `ExtendAsync`, `ReopenAsync`) and the use cases that look up a phase MUST check the name is in the night's mode's phase list. HTTP and MCP keep the strings `HostCall` and `Voting` and their shapes (Q-5).
- **FR-004**: Each stage strategy MUST be able to declare the member messages for the phase it runs: the message kind, the trigger as "the phase I run, opened" or "the phase I run, reminder n" (never a literal phase id such as `HostCall` or `Voting`; those belong to the mode), its subject, body, button text, link, help text and its place in the My messages list. The mode maps each of its phases to the strategy that runs it (Democracy: `HostCall` to host selection, `Voting` to participant choice). `Volunteer` declares `NominationsOpen`; `RankedChoice` declares `VotingOpen`, `VotingClosesSoon`, `VotingClosesSoon2` and `VotingClosesSoon3`, with today's wording.
- **FR-004a**: The My messages page (`Channels.razor`) and its API operation (`GET`/`PUT /api/me/notifications`, with the `/me/emails` and `/me/channels` aliases) and MCP tools (`get_my_emails`, `set_my_email`, `set_my_browser_notification`) MUST list the phase message kinds from the strategies' declarations, with the non-phase kinds Notifications owns, in today's page order and with today's help text. Each row of `GET`/`PUT /api/me/notifications` (and so the three MCP tools) gains a `help` property, filled from the declaration, and its `when` comes from the declarations too; the page reads both from the API and keeps no text or kind names of its own. The API list follows the page's order (only `VotingClosesSoon2`/`3` move, from 9th/10th to 4th/5th). The screen looks exactly as today; API and MCP callers see one added property and that order. Same operation and tools, so parity holds.
- **FR-005**: Notifications MUST send phase messages from the declarations of the night's strategies, read through a Selection query contract, and MUST keep no phase list: its `PhaseKind` enum and `MessageRules.ForPhase` are removed, and the fixed phase wording in `NotificationsApplication.cs:178-183, 201-205` comes from the declarations.
- **FR-006**: Message kind names, stored preferences and stored messages MUST NOT change. Messages not tied to a phase (tables published, seat changed, night cancelled or moved, role changed, name claimed) stay in Notifications.
- **FR-007**: Nothing a person sees on a screen changes. Every API operation and MCP tool keeps its shape and wording, except the My messages rows' added `help` property and their order (FR-004a). No operation, tool or screen is added or removed.

### Key Entities

- **Phase list**: the ordered phase ids a selection mode declares.
- **Message declaration**: a message kind, its trigger (phase id and event), its wording and link, declared by the strategy that owns it.

## Success Criteria *(mandatory)*

- **SC-001**: A test finds the phases created for a Democracy night (with and without a schedule) identical to today's in ids, order, times and reminders.
- **SC-002**: A test finds every phase message queued for a Democracy night identical to today's, field by field, on email and browser.
- **SC-003**: A boundary test fails if a type named `PhaseKind` exists in Selection or Notifications, or if Notifications names `HostCall` or `Voting`.
- **SC-004**: A test adds a fake mode with three phases in the test project only and finds three phases created, with no edit to Selection or Notifications.
- **SC-004a**: A test pins the My messages list exactly: today's eleven kinds in today's page order (`Channels.razor:128`) with today's help text and "when" text (`Channels.razor:260-274`), as read by the page, `GET /api/me/notifications` and `get_my_emails`; the page holds no help text, "when" text or message kind names of its own.
- **SC-005**: The parity test and the architecture checks pass on the commit.
- **SC-006**: By hand on the deployed test site, on phone and desktop with real data, a night's host call and voting open, close and send their messages as before.

## Vertical slice

Slice reached: a Democracy night opens with phases taken from Democracy and sends the phase messages declared by its strategies, from the night's opening event through Selection's phases to the member's inbox.

- Shows: a test opens a Democracy night and finds its phases and every phase message identical to today's, with no `PhaseKind` left in Selection or Notifications.
- Shows: a test-only mode with three phases gets three phases without editing Selection or Notifications.
- Shows: a test finds the My messages list, order and help text identical to today's on the page, the API and MCP.
- Screen: My messages (`Channels.razor`) reads its list from the declarations; it looks exactly as today.
- API: `GET`/`PUT /api/me/notifications` keep their shape and list; phase operations keep the strings `HostCall` and `Voting`; the check is "in this night's mode's phase list".
- MCP: `get_my_emails`, `set_my_email`, `set_my_browser_notification` keep their shape and list; `open_phase`, `close_phase`, `extend_phase`, `reopen_phase` take the same names.
- Data: none: stored phases already hold the id strings; preferences and messages keep their kind names.

## Size, scope and what it touches

**Size**: one work package, one pull request. Medium.

**Out of scope**: WP1 (night snapshot of table building), WP3 (Borda points, default strategy, phase schedule out of Membership; the `"Voting"` reminder read at `NotificationsApplication.cs:336-337` moves with the phase schedule there), WP4 (`StrategyTests`, test kit), renaming Volunteer (#98 wording), any new mode, strategy or message.

## Assumptions

- Stored phase kinds are already the strings `HostCall` and `Voting`, so replacing the enum needs no data change. Validated: `SelectionAdapters.cs:56` (`HasConversion<string>()`).
- The night's mode is already frozen per night in Selection. Validated: `NightSettings.Mode` (`NightSettings.cs:17`) taken by `NightSettingsSnapshot` (`SelectionApplication.cs:103-115`).
- Democracy is the only selection mode today. Validated: only `Democracy.cs` implements `ISelectionMode` under `src/Selection/Modes/`.
- Phase names on the wire stay `HostCall` and `Voting`. Validated: item.md Q-5 (settled 2026-12-15).
- The host call's messages belong to the host selection strategy and voting's to the participant choice strategy. Validated: Q-1 settled (a) in `.specify/reviews/options-114.md`.
- My messages is served by one API operation and three MCP tools that already exist. Validated: `NotificationsApi.cs:20-25` (`/me/notifications`, `/me/emails`, `/me/channels`) and `EmailTools.cs:12-29`.
- `PhaseKindDto` becomes a string phase id in Selection's contracts without changing the JSON on the wire. Not validated: depends on how the API serialises the enum today; checked in the plan.

## Docs

- Selection: `src/Selection/README.md`, `src/Selection/Modes/README.md`, `src/Selection/Modes/Democracy/README.md` updated (mode declares its phases).
- Notifications: `src/Notifications/README.md` and `src/Notifications/Channels/Email/README.md` updated (phase messages come from strategies).
- `docs/specs/architecture.md`, data model and contracts reconciled; root README unchanged unless it names the phase list.
- Seating, GameNights, Membership, Library: unchanged.

## New permanent names

- `ISelectionMode.Phases` (the mode's ordered phase ids).
- A message declaration type in Selection's contracts (name settled in the plan, e.g. `PhaseMessage`).
