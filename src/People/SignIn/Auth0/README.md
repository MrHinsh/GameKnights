# Auth0 (People › SignIn)

## Why it exists

Members who want an account should not need a new password. Auth0 lets them sign in with an emailed code, Google or Microsoft. Each club uses its own free Auth0 tenant, so no club depends on another.

## What it allows

- Members sign in with an emailed code, Google or Microsoft.
- Organisers and hosts use the screens that need an account.
- Someone who signs in with a new method but the same verified email stays the same person.

## How it works

1. A member chooses Sign in.
2. The app's one sign-in address, `/sign-in`, sends them on to the club's Auth0 page (`/auth/sign-in`), and brings them back to the page they wanted.
3. They prove who they are by code, Google or Microsoft.
4. Auth0 returns them to `/signin-oidc`. They are found or created by verified email, and the club's own `club` cookie is issued. `Auth0Email` reads `email` with `email_verified` (from the token, or for an MCP access token that leaves them out, from the tenant's userinfo); an email Auth0 doesn't report as verified never joins an existing account, it makes a separate one.
5. Signing out also ends the Auth0 session.

Decided by Martin 2026-12-11, not built (FR-027b, T251): once linked, a person is found by their Auth0 identity (provider and subject), never by email, so a changed email at Auth0 leaves them the same person. The verified email Auth0 gives at first sign-in becomes their notifications email by default; they change it on My account, and the sign-in itself is never changed on the site.

On a test site only, a first sign-in with an email Auth0 reports as verified also links the tester to the scenario person pre-linked to that email, and stores their Auth0 user id (sub) on the link (FR-038d; see [SignIn](../README.md)). Not built.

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
