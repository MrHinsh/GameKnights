# Development (People › SignIn)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

This option supports isolated local verification only and does not count as a second production-capable sign-in. The second real option remains feature002. Test-only explicit scenario prelinks remain an exception, not a production email-matching rule.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Developers and tests need to sign in as different members quickly, without a real identity provider. Development stands in for Auth0 on a developer's machine. It is never mapped outside development.

## What it allows

- Developers sign in as any seeded member.
- Developers sign in as someone new by email, as if they had entered a one-time code.

## How it works

1. A developer chooses Sign in.
2. The app's one sign-in address, `/sign-in`, sends them to `/dev/sign-in`, which lists the seeded members, with a form for a new email.
3. They pick a member, or enter an email.
4. The club's `club` cookie is issued for that person.

---

## Settings

From configuration:

| Setting | What it changes | Default |
| --- | --- | --- |
| `Auth:UseDevelopmentSignIn` | Turns this sign-in on outside the Development environment | false (always on in Development) |

## Journeys

### Organiser

- Sign in as a seeded organiser → `/dev/sign-in`.

### Host

- Sign in as a seeded member → `/dev/sign-in`.

### Attendee

- Sign in as someone new → `/dev/sign-in`. The club link works without signing in.

## Technical

- **Extension point interface:** `ISignIn` and `IClubPrincipals` in `GameKnights.People.Contracts`; the host adds and maps it.
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own.
- **Projects:** `GameKnights.People.SignIn.Development` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
