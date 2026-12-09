# Notifications: Channels

**Decides:** how a message reaches a member.

**Who chooses:** each member turns channels on in their settings; the deployment configures what is available.

**Interface:** `INotificationChannel` (Notifications.Contracts).

| Strategy | How it works |
| --- | --- |
| [Email](Email/README.md) | Sends email over SMTP; off until configured. |
