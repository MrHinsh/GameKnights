# Email (Notifications › Channels)

## Why it exists

Members need to know when to nominate, when to vote and where they sit. Email reaches almost everyone without installing anything. It is off until a deployment sets up a mail server.

## What it allows

- Members get an email at each step of a night, and choose which ones.
- Organisers and hosts learn when tables are published.

## How it works

1. Something happens on a night, such as voting opening.
2. Notifications finds the members who want that message by email.
3. Email sends it through the deployment's mail server (SMTP).

---

## Settings

From configuration (the `Email` section):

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

### Host

- Get "nominations open" and "tables published" → their inbox.

### Attendee

- Choose which emails to get → Your emails (`/me/channels`). Needs an account; the club link sends no email.

## Technical

- **Extension point interface:** `INotificationChannel` in `GameKnights.Notifications.Contracts`.
- **Phases:** none.
- **Messages:** sends Notifications' messages (`NominationsOpen`, `VotingOpen`, `VotingClosesSoon`, `TablesPublished`, `SeatChanged`); adds none.
- **Data:** none of its own; channel choices are Notifications' data.
- **Projects:** `GameKnights.Notifications.Channels.Email` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
