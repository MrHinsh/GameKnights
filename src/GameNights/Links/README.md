# Links

## Scope and acceptance

A club link and remembered attendee access remain distinct from account sign-in. Sign-out forgets current-browser club access and disables its push subscription, not other browsers. Public navigation does not expose private night data or grant permission; selection of an existing eligible name-only entry does not claim an account.

[Approved decisions](../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

People take part from links: the club link and the setup link. Those links must be safe to share and impossible to forge.

## What choosing it decides

How signed links are made and read. The deployment chooses; there is one strategy today.

## How the choices differ

Only one strategy exists, so there is nothing to compare yet.

## Strategies

| Name | In one line | Status |
| --- | --- | --- |
| [DataProtection](DataProtection/README.md) | Links signed with the deployment's ASP.NET Core Data Protection key ring. | Built |
