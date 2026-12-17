# SignIn

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Account matching is provider+subject only. Development sign-in is test substitution and does not satisfy the second production option; feature002 must provide it. Provider configuration is deployment-managed; Admin can read safe readiness only. Sign-out clears current-browser remembered club access/subscription as well as sign-in, without affecting other browsers.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Some screens need a signed-in identity, such as building tables; nominating games does not require an account. Each club must be able to choose how people prove who they are, without changing code.

## What choosing it decides

How someone proves who they are before the club's `club` cookie is issued. The deployment chooses, by configuration: Development in the Development environment (or with `Auth:UseDevelopmentSignIn`), Auth0 otherwise.

## How the choices differ

Auth0 is for real clubs: emailed code, Google or Microsoft. Development is for developers and tests only, and never runs outside development.

## Linking testers to scenario people (test data only)

Production accounts are identified by provider and subject, never email (FR-027b). The following
verified-email prelinks are an explicit test-only exception, not automatic production account joining.

Decided 2026-12-10 (FR-038d, T239; implemented, acceptance tracked separately). When a test site is seeded from a scenario file, each scenario person listed in the private, git-ignored `private/test-accounts.json` (Key Vault on a deployed test site) is pre-linked to a tester by email, or linked at once by Auth0 user id (sub), with a role: member, host, organiser or system admin. On first Auth0 sign-in, an email Auth0 reports as verified links the tester to that person, gives the role and stores the sub on the link, which the link follows from then on. An unverified email never links anyone. The scenario file holds no emails. It never touches a real club's accounts, and no screen sets it.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [Auth0](Auth0/README.md) | Sign in with the club's own Auth0 tenant: emailed code, Google or Microsoft. | Built |
| [Development](Development/README.md) | Pick a seeded member, or sign in as someone new by email, with no identity provider. | Built |
