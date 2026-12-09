# Email (Notifications › Channels)

## Why it exists

Members need to know when to nominate, when to vote and where they sit. Email reaches almost everyone without installing anything. It is off until an organiser sets up the club's mail account in the app.

## What it allows

- Members get an email at each step of a night, and choose which ones.
- Organisers and hosts learn when tables are published.

## How it works

1. Something happens on a night, such as voting opening.
2. Notifications finds the members who want that message by email.
3. Email sends it through the club's own mail account (SMTP), the one an organiser set up on Email setup (`/organiser/email`). While email is off, nothing is sent.

---

## Settings

The club's mail account is set up in the app by an organiser, on Email setup (`/organiser/email`): the server, port, from address, user name and password, and whether email is on. Notifications keeps it, with the password encrypted; see [Notifications](../../README.md). Decided 2026-12-09, not built: Email setup moves from the organiser area to the System admin area (FR-051a; task T192), and who may use that area is to confirm.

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
- Set up the club's mail account and send a test → Email setup (`/organiser/email`).
- Hear that another organiser made them an organiser, or stepped them down → their inbox.

### Host

- Get "nominations open" and "tables published" → their inbox.

### Attendee

- Choose which emails to get → Your emails (`/me/channels`). Needs an account; the club link sends no email.

## Technical

- **Extension point interface:** `INotificationChannel` in `GameKnights.Notifications.Contracts`.
- **Phases:** none.
- **Messages:** sends Notifications' messages (`NominationsOpen`, `VotingOpen`, `VotingClosesSoon`, `TablesPublished`, `SeatChanged`, `NightCancelled`, `NightMoved`, `RoleChanged`); adds none.
- **Data:** none of its own; channel choices are Notifications' data.
- **Projects:** `GameKnights.Notifications.Channels.Email` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
