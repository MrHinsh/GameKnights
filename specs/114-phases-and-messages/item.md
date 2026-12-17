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

# #114 Architecture (#55 WP2): a night's phases and messages come from its own selection mode

Type: Product Backlog Item (architecture; nothing a customer sees changes). Parent: #55, Step 2.

## Where the fixed copies live
- Selection: `PhaseKind` in `src/Selection/GameKnights.Selection/Domain/Phases/Phase.cs:5-9`; `SetUpPhases` in `src/Selection/GameKnights.Selection/Application/SelectionApplication.cs:147-165`; `PhaseKindDto` in `src/Selection/GameKnights.Selection.Contracts/SelectionContracts.cs:6`.
- Notifications: `PhaseKind` and `MessageRules.ForPhase` in `src/Notifications/GameKnights.Notifications/Domain/Messages.cs:31-36, 141-147`; handlers and wording in `src/Notifications/GameKnights.Notifications/Application/NotificationsApplication.cs:49-50, 178-205, 236-256`; the page list in `src/Notifications/GameKnights.Notifications.Razor/Pages/Me/Channels.razor:128, 260-274`.

## Vertical slice

### Step 1: A Democracy night runs and messages members exactly as today, with its phases from its mode and its messages from its strategies
- Shows: a test opens a Democracy night and finds its phases, every phase message and the My messages list, order and help text identical to today's, with no `PhaseKind` left in Selection or Notifications; a test-only mode with three phases gets three phases with no edit to either.
- Screen: My messages (`Channels.razor`) reads its list from the strategies' declarations and looks exactly as today.
- API: `GET`/`PUT /api/me/notifications` keep their shape and list; phase operations keep `HostCall` and `Voting`, checked against the night's mode's phase list.
- MCP: `get_my_emails`, `set_my_email`, `set_my_browser_notification` and the phase tools keep their shape, names and list.
- Data: not needed: stored phases already hold the id strings, and preferences and messages keep their kind names.

## End-to-end scenarios
- A Democracy night opens; its host call and voting are created from Democracy's phase list (`src/Selection/GameKnights.Selection/Application/SelectionApplication.cs`), open, remind and close as today, and members get "Nominations are open", "Voting is open" and the three "Voting closes" messages with today's wording (`src/Notifications/GameKnights.Notifications/Application/NotificationsApplication.cs`).
- A member opens My messages (`src/Notifications/GameKnights.Notifications.Razor/Pages/Me/Channels.razor`), or calls `get_my_emails`, and sees today's eleven kinds in today's order with today's help text; turning one off still stops it.
- An organiser closes, opens, extends and reopens `HostCall` and `Voting` by screen, API and MCP as today; an unknown phase name is refused.

## Permanent names
- `ISelectionMode.Phases` (the mode's ordered phase ids), in Selection's contracts.
- The message declaration type in Selection's contracts that strategies implement (name settled in the plan).

## Settled questions
- Q-1 settled (a): each strategy owns the messages for the phase it runs, declared as "the phase I run, opened / reminder n", never the literal `HostCall`/`Voting` ids. Reason: phase ids belong to the mode; naming them in a strategy would bring the fixed list back. Reviewed: `.specify/reviews/options-114.md`.
- Q-2 settled (a): the My messages page reads its list from the strategies' declarations, in this package, with a test pinning today's order and help text. Reason: a fixed page list is a third copy, and a new strategy's message could not be turned off. Reviewed: `.specify/reviews/options-114.md`.

- PhaseMessage, PhaseMessageTrigger, PhaseMessageLink, ModePhase, SelectionStage (Selection contracts): approved by Martin: "approved".
