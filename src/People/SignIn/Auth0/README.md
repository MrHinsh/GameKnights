# Auth0 (People › SignIn)

## Why it exists

Members who want an account should not need a new password. Auth0 lets them sign in with an emailed code, Google or Microsoft. Each club uses its own free Auth0 tenant, so no club depends on another.

## What it allows

- Members sign in with an emailed code, Google or Microsoft.
- Organisers and hosts use the screens that need an account.
- Someone who signs in with a new method but the same verified email stays the same person.

## How it works

1. A member chooses Sign in.
2. The app sends them to the club's Auth0 page (`/auth/sign-in`).
3. They prove who they are by code, Google or Microsoft.
4. Auth0 returns them to `/signin-oidc`. They are found or created by verified email, and the club's own `club` cookie is issued.
5. Signing out also ends the Auth0 session.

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

- Sign in → `/auth/sign-in`.

### Host

- Sign in to nominate games → `/auth/sign-in`.

### Attendee

- Sign in, if they want an account → `/auth/sign-in`. Not needed: the club link works without an account.
- A failed sign-in → `/auth/sign-in-failed`.

## Technical

- **Extension point interface:** `ISignIn` and `IClubPrincipals` in `GameKnights.People.Contracts`; the host adds and maps it.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; identities are People's data.
- **Projects:** `GameKnights.People.SignIn.Auth0` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
