# Notifications

> **If you are editing a design, you MUST read [the design canvas rules](../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Name-only participants can explicitly subscribe each browser through the club link; deliver eligible night kinds to all enabled devices, respecting per-kind/channel preferences. Sign-out revokes current browser only. Reminder defaults720/300/60 each email+browser; no manual-close reminders. Organiser plain-subject/safe-Markdown messages support all members/night participants/individuals, hidden addresses and reviewed idempotent sending. People supplies active confirmed email only. These are approved targets with remaining code/design gaps.

[Approved decisions](../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Members need to be told when to act and where they sit, without checking the app. Notifications sends each message through the channels each member chose.

## What it owns

Messages, each member's channel choices, and the club's email setup: the club's own mail account, which a system admin enters in the app. Phase messages ("nominations open", "voting open", the three "voting closes soon" reminders) are not worded here: the stage strategy that runs the phase declares each one (`PhaseMessage` in Selection's contracts), and Notifications sends what the night's strategies declare, read through `ISelectionQueries.GetPhaseMessagesAsync`. It keeps no phase list of its own and names no phase (#114). The messages not tied to a phase ("you have a place" for someone waiting who is given one, kind `PlaceOnNight`, by email and in the browser, #113; tables published, seat changed, night cancelled or moved, role changed and name claimed) stay worded here. My messages lists the declared phase messages first, in their declared order, then these; the kind names, and so stored preferences and messages, never change. Its password is stored encrypted (Data Protection), never shown again and never in the deployment's configuration.

Decided by Martin 2026-12-11, implemented (FR-027b, T251; deployed acceptance remains separate): emails go only to the member's notifications email, held by People and separate from their sign-in; it defaults to the email from sign-in and the member changes it on My account. A member with none gets no emails.

Besides the messages for each step of a night, it tells a person when another organiser makes them an organiser or steps them down ("You're now an organiser of …", "You're no longer an organiser of …"), unless they turned that email off. Nobody is told about a change they made themselves.

Projects: `GameKnights.Notifications` (Domain/, Application/, Data/ and Api/), `GameKnights.Notifications.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.Notifications.Razor` (screens).

## Extension points

- [Channels](Channels/README.md): how a message reaches a member.

## Shared screens

Design boards (each screen is built to its board, with the later decisions in [the design canvas README](../../docs/design-canvas/README.md#later-decisions-that-override-the-boards); a screen with no board is not built until Martin approves one): Notifications [board 19](../../docs/design-canvas/notifications/core/Notifications.html) replaces board 5; Email setup uses approved [board 26](../../docs/design-canvas/notifications/core/AdminEmail.dc.html).

- Notifications (`/me/notifications`, board 19, inside the account page `/me`; `/me/emails` and `/me/channels` redirect there): a member chooses, per notification, email, a browser notification or both. The three "closes soon" reminders are their own rows, with the club's times. "Turn on notifications" subscribes the browser (Web Push, [WebPush channel](Channels/WebPush/README.md)). Only the member changes their personal notification preferences; organiser editing was withdrawn (FR-027a/NM-35).
- Email setup (`/admin/email`, system admins only; `Pages/Admin/EmailSetup.razor`, reached from the header's Admin link, not the organiser menu): the system admin enters the club's mail account (server, port, from address, user name, password), switches email on and sends themself a test. Email is off until this is done, and nobody gets any until then. A blank password keeps the one saved. Each change is in the audit trail, without the password. Read and saved through `GET` and `PUT /api/club/email`; the test is `POST /api/club/email/test`; each refuses anyone but a system admin (`not-system-admin`; T192). Up to 3 "closes soon" reminders per phase, by email (task T220, built 2026-12-10). Decided 2026-12-10: browser notifications are slice 1, alongside email, since email is unlikely to be available at launch and cannot reach people who do not sign in; the reminders default to 12 hours, 5 hours and 1 hour before the close; Q02 now chooses email plus browser for each; the device opt-in control is implemented to approved board 19 (T226). Subscriptions currently require an account; Q03 now requires the additional accountless multi-browser journey, still to implement.

## AI assistant tools (MCP)

`GameKnights.Notifications.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../docs/archive/001-first-slice/contracts/mcp-tools.md).

- `get_my_emails`, `set_my_email`, `set_my_browser_notification`: which club notifications you get, by email and in the browser. (`EmailTools`)
- System admins: `get_email_setup`, `set_email_setup`, `send_test_email`: the club's mail account, whether email is on, and a test email to yourself. A password is never sent through an assistant: `set_email_setup` keeps the stored one, and the system admin types it on the Email setup screen. (`EmailSetupTools`)
