# Email (Notifications › Channels)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Only active confirmed notification addresses may receive normal messages; pending replacement keeps the prior confirmed destination until activation/removal. Organisers see status only, never addresses. Return structured safe SMTP failure categories without credentials/raw exceptions. Import does not activate contact email. Confirmation itself uses designated email delivery.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Members need to know when to nominate, when to vote and where they sit. Email reaches almost everyone without installing anything. It is off until an organiser sets up the club's mail account in the app.

## What it allows

- Members get an email at each step of a night, and choose which ones.
- Organisers and hosts learn when tables are published.

## How it works

1. Something happens on a night, such as voting opening.
2. Notifications finds the members who want that message by email.
3. Email sends it through the club's own mail account (SMTP), the one a system admin set up on Email setup (`/admin/email`). While email is off, nothing is sent.

---

## Settings

The club's mail account is set up in the app by a system admin, on Email setup (`/admin/email`): the server, port, from address, user name and password, and whether email is on. Notifications keeps it, with the password encrypted; see [Notifications](../../README.md).

For development only, from configuration (the `Email` section), which Aspire switches on for its mail catcher. Outside the Development environment these settings are ignored, so a deployment sends email only through the account set up in the app. An account set up in the app wins over them:

| Setting | What it changes | Default |
| --- | --- | --- |
| `Email:Enabled` | Turns email sending on | false |
| `Email:SmtpHost` | The mail server | localhost |
| `Email:SmtpPort` | The mail server's port | 25 |
| `Email:From` | The sender address | club@example.test |
| `Email:UserName`, `Email:Password` | The mail server login | none |
| `Email:EnableSsl` | Uses an encrypted connection | false |

## Journeys

### Organiser

- Get "tables published" and other emails → their inbox.
- Set up the club's mail account and send a test → Email setup (`/admin/email`, system admins).
- Hear that another organiser made them an organiser, or stepped them down → their inbox.

### Host

- Get "nominations open" and "tables published" → their inbox.

### Attendee

- Choose which emails to get → Your emails (`/me/channels` as built; `/me/emails` decided 2026-12-10, T218). Needs an account; the club link sends no email.

## Technical

- **Extension point interface:** `INotificationChannel` in `GameKnights.Notifications.Contracts`.
- **Phases:** none.
- **Messages:** sends whatever Notifications queues: the phase messages the night's strategies declare (`NominationsOpen`, `VotingOpen`, `VotingClosesSoon`, `VotingClosesSoon2`, `VotingClosesSoon3`) and Notifications' own (`ReserveGotPlace`, `TablesPublished`, `SeatChanged`, `NightCancelled`, `NightMoved`, `RoleChanged`, `NameClaimed`); adds none.
- **Data:** none of its own; channel choices are Notifications' data.
- **Projects:** `GameKnights.Notifications.Channels.Email` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
