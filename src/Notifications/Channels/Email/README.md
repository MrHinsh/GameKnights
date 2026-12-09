# Notifications.Channels: Email

## How it works

Sends each message as an email over SMTP. Off until a deployment turns it on.

## Settings

| Setting | Default |
| --- | --- |
| `Email:Enabled` | false |
| `Email:SmtpHost` | localhost |
| `Email:SmtpPort` | 25 |
| `Email:From` | club@example.test |
| `Email:UserName`, `Email:Password` | none |
| `Email:EnableSsl` | false |

## Front ends

Members turn email on or off at `/me/channels` (Notifications.Razor).
