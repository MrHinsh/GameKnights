# Channels

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Channel adapters deliver eligible messages chosen by owning rules, not decide audiences. Email and every enabled browser are defaults for scheduled reminders/organiser messages subject to preferences. Browser subscriptions do not confer account identity; security codes/confirmation links retain their designated channel.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Members need to hear when to nominate, when to vote and where they sit. Different members prefer different ways to be told.

## What choosing it decides

How a message reaches a member. Each member chooses which messages they get; the deployment sets up which channels are available. The club's mail account for Email is not the deployment's: a system admin sets it up in the app, on Email setup (`/admin/email`; see [Notifications](../README.md)).

## How the choices differ

Email reaches anyone with an address. Web push would reach members who install the app on their phone. Decided 2026-12-10: browser notifications are slice 1, alongside email (task T226), because email is unlikely to be available at launch and cannot reach people who do not sign in; their "turn on notifications" control waits on a design Martin approves.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Email](Email/README.md) | Sends each message as an email over SMTP; off until set up. | Built |
| WebPush | Sends each message as a web push notice. | Not built |
