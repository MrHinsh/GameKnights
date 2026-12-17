# Auth0 (People › SignIn)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Verified first-sign-in email may initialise the confirmed notification destination, never match/link another account. Provider setup remains deployment/Key Vault configuration; Admin displays safe readiness and guidance. Subsequent contact changes require independent confirmation and do not change identity.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Members who want an account should not need a new password. Auth0 lets them sign in with an emailed code, Google or Microsoft. Each club uses its own free Auth0 tenant, so no club depends on another.

## What it allows

- Members sign in with an emailed code, Google or Microsoft.
- Organisers use screens that need an account; hosting and nominating remain available by club link.
- Accounts are identified by Auth0 provider and subject. The earlier automatic same-email joining
  rule is superseded by FR-027b (approved 2026-12-11) and its code was removed (T256, 2026-12-14).

## How it works

1. A member chooses Sign in.
2. The app's one sign-in address, `/sign-in`, sends them on to the club's Auth0 page (`/auth/sign-in`), and brings them back to the page they wanted.
3. They prove who they are by code, Google or Microsoft.
4. Auth0 returns them to `/signin-oidc`. Their provider and subject identify the account, and the club's own `club` cookie is issued. A verified email, when supplied, defaults the separate notifications email; it is not an account-matching key. MCP tokens need no email; an already-known provider/subject remains usable without one. Any remaining requirement for email on creation is an implementation gap against FR-027b, not a new approved identity rule.
5. Signing out also ends the Auth0 session.

Decided by Martin 2026-12-11 (FR-027b, T251): a person is found by their Auth0 identity (provider and subject), never by email, so a changed email at Auth0 leaves them the same person. The separate notifications email UI is implemented; that does not establish full identity-contract compliance or deployed acceptance. Confirmation before replacement activation and organiser status-only visibility are required by FR-027b/027c (T261); implementation evidence remains outstanding.

On a test site only, the implemented FR-038d prelink allows a first sign-in with an email Auth0 reports as verified to link the tester to the designated scenario person, storing their Auth0 user id (sub) on the link (see [SignIn](../README.md)). This is an explicit test-only exception, not production same-email account joining.

The Auth0 sign-in page wears the club's theme: `Setup-Environment.ps1` sets its colours and logo from the theme's `theme.json` (docs/environment-setup.md).

---

## Settings

From configuration (the `Auth0` section):

| Setting | What it changes | Default |
| --- | --- | --- |
| `Auth0:Domain` | The club's Auth0 tenant; without it Auth0 is not added | none |
| `Auth0:ClientId` | The app's id at Auth0 | none |
| `Auth0:ClientSecret` | The app's secret at Auth0, kept in Key Vault | none |

## Journeys

### Organiser

- Sign in → `/sign-in`, then `/auth/sign-in`.

### Host

- Sign in, if they want an account → `/sign-in`, then `/auth/sign-in`. Not needed to nominate games: the club link works without an account.

### Attendee

- Sign in, if they want an account → `/sign-in`, then `/auth/sign-in`. Not needed: the club link works without an account.
- A failed sign-in → `/auth/sign-in-failed`, which shows the notice at `/notice/sign-in-failed`.

## Technical

- **Extension point interface:** `ISignIn` and `IClubPrincipals` in `GameKnights.People.Contracts`; the host adds and maps it.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; identities are People's data.
- **Projects:** `GameKnights.People.SignIn.Auth0` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
