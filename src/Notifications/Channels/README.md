# Channels

## Why it exists

Members need to hear when to nominate, when to vote and where they sit. Different members prefer different ways to be told.

## What choosing it decides

How a message reaches a member. Each member chooses which messages they get; the deployment sets up which channels are available. The club's mail account for Email is not the deployment's: an organiser sets it up in the app, on Email setup (`/organiser/email`; decided 2026-12-09, not built: the page moves to the System admin area, see [Notifications](../README.md)).

## How the choices differ

Email reaches anyone with an address. Web push would reach members who install the app on their phone. Decided 2026-12-10: browser notifications are slice 1, alongside email (task T226), because email is unlikely to be available at launch and cannot reach people who do not sign in; their "turn on notifications" control waits on a design Martin approves.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Email](Email/README.md) | Sends each message as an email over SMTP; off until set up. | Built |
| WebPush | Sends each message as a web push notice. | Not built |
