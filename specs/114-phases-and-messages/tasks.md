# Tasks: #55 WP2 (#114) — A night's phases and messages come from its own selection mode

Input: [spec.md](spec.md), [plan.md](plan.md). [P] = can run in parallel. Tests first in each phase.

## Phase 0 — Gate

- [x] T000 Martin approves the permanent names `PhaseMessage` (and `PhaseMessageTrigger`, `PhaseMessageLink`, `ModePhase`, `SelectionStage`) and their shape (plan.md "Proposed name"). Nothing below T010 starts before this.

## Phase 1 — Pin today's behaviour (tests against current code)

- [x] T001 [P] SC-001 snapshot test: phases of a Democracy night with and without a schedule (ids, order, opens/closes, reminders) — `tests/Selection`.
- [x] T002 [P] SC-002 golden test: every phase message (kind, recipients, subject, body, button, link, channel) on email and browser for opened and reminders 1-3 — `tests/Notifications`.
- [x] T003 [P] SC-004a test: My messages list (eleven kinds, order, help text) as read by `Channels.razor`, `GET /api/me/notifications`, `get_my_emails`.
- [x] T004 [P] Wire tests: phase operations accept `HostCall`/`Voting` in any case and `"0"`/`"1"`; unknown name gives `There's no phase called "{kind}".`; `PhaseControlView.Kind` is `"HostCall"`/`"Voting"`.
- [x] T005 [P] Outbox test: a stored `PhaseOpened`/`PhaseClosingSoon`/`PhaseClosed`/`PhaseChanged` payload with numeric `kind` deserialises to the right phase.

## Phase 2 — US1: phases come from the mode

- [x] T010 Add `ISelectionMode.Phases`, `ModePhase`, `SelectionStage` to `SelectionSlots.cs`; Democracy declares `HostCall`→HostSelection, `Voting`→ParticipantChoice.
- [x] T011 Replace `PhaseKindDto` with string phase ids in `SelectionContracts.cs`; add `PhaseIdJsonConverter` on the four events (T005).
- [x] T012 Remove `PhaseKind`; `Phase.Kind` string; `SetUpPhases` iterates the night's mode (default-mode fallback); no migration.
- [x] T013 `PhaseLookup` (case-insensitive, numeric position, today's refusal); use in `Change` and the lookups at `SelectionApplication.cs:193, 280, 331, 402`, `Ballot.cs:80` (by stage, not kind).
- [x] T014 Hosts: `NightControlScreen`, `DashboardScreen`, `HostCallScreen`, `ClubImport`, `SampleClub`, `SheetClub` use string ids.
- [x] T015 SC-004 test: test-only three-phase mode gets three phases with no Selection/Notifications edit.

## Phase 3 — US2: messages come from the strategies

- [x] T020 Add `PhaseMessage` types (approved shape) and default `Messages` on the stage slots; `ISelectionQueries.GetPhaseMessagesAsync`.
- [x] T021 [P] `Volunteer` declares `NominationsOpen`; `RankedChoice` declares `VotingOpen`, `VotingClosesSoon`, `2`, `3`, with today's wording, labels, help and order.
- [x] T022 Start-up check: one owner per message kind.
- [x] T023 Notifications: remove `PhaseKind`, `ForPhase`, phase lines of `MessageText.For`/`Label`; handlers and `SendMessages` use declarations; link target resolved by the link builder.
- [x] T024 My messages: `Channels.razor`, `NotificationsApi`, `EmailTools` read declarations + own kinds (T003 stays green). The page takes the list and order from the API; its help text stays on the page, as carrying it through the API would add a field to `GET /api/me/notifications` (FR-007): Martin to decide.
- [x] T025 SC-003 boundary test: no `PhaseKind` in Selection/Notifications; Notifications names no `HostCall`/`Voting`.

## Phase 4 — Docs, checks, hand test

- [ ] T030 [P] Update `src/Selection/README.md`, `src/Selection/Modes/README.md`, `src/Selection/Modes/Democracy/README.md`, `src/Notifications/README.md`, `src/Notifications/Channels/Email/README.md`; reconcile `docs/specs/architecture.md`, data model, contracts; run `/speckit-analyze`.
- [x] T031 All tests, parity test, architecture checks (Screaming, Hexagonal, Modular Monolith) pass (`wslc` for containers).
- [ ] T032 Manager deploys to `ssbg`; SC-006 by hand on phone and desktop with real data.
