# Notifications

Messages to members through each member's chosen channels.

## Projects

- `GameKnights.Notifications`: rules (Domain/), use cases (Application/), data (Data/) and API endpoints (Api/).
- `GameKnights.Notifications.Contracts`: the only code shared across the API: requests, responses, events, queries and extension point interfaces.
- Screens: `GameKnights.Notifications.Razor`: a member's email settings (`/me/channels`).

## API

`MapNotificationsApi`: a member's email settings.

## Extension points

| Extension point | What it decides |
| --- | --- |
| [Channels](Channels/README.md) | How a message reaches a member |
