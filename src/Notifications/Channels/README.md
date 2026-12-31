# Channels

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Why it exists

Members need to hear when to nominate, when to vote and where they sit. Different members prefer different ways to be told.

## What choosing it decides

How a message reaches a member. Each member chooses which messages they get; the deployment sets up which notification channels are available. The club's mail account for Email is not the deployment's: a system admin sets it up in the app, on Email setup (`/admin/email`; see [Notifications](../README.md)).

## How the choices differ

Email reaches anyone with an address. Web push reaches a member in each browser where they press "Turn on notifications".

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Email](Email/README.md) | Sends each message as an email over SMTP; off until set up. | Offered |
| [WebPush](WebPush/README.md) | Sends each message as a browser notification. | Offered |
