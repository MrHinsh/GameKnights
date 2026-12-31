# Email (Notifications › Channels)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Members need to know when to nominate, when to vote and where they sit. Email reaches almost everyone without installing anything. It is off until a system admin sets up the club's mail account in the app.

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

- Get "offering opens" and "tables published" → their inbox.

### Attendee

- Choose which emails to get → Notifications (`/me/notifications`). Needs an account; the club link sends no email.

## Technical

- **Extension point interface:** `INotificationChannel` in `GameKnights.Notifications.Contracts`.
- **Phases:** none.
- **Messages:** sends whatever Notifications queues: the phase messages the night's strategies declare (`NominationsOpen`, `VotingOpen`, `VotingClosesSoon`, `VotingClosesSoon2`, `VotingClosesSoon3`) and Notifications' own (`PlaceOnNight`, `TablesNotOutYet`, `TablesPublished`, `NoTableYet`, `SeatChanged`, `NightCancelled`, `NightMoved`, `RoleChanged`, `NameClaimed`); adds none.
- **Data:** none of its own; notification channel choices are Notifications' data.
- **Projects:** `GameKnights.Notifications.Channels.Email` (core). No `.Razor` or `.Mcp` project.
