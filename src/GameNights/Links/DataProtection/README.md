# DataProtection (GameNights › Links)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

## Scope and acceptance

Current-browser sign-out invalidates/clears its remembered access; browser subscriptions are separately owned/revoked by Notifications through composition, not by this link codec. A valid link is not authority to modify a protected account or arbitrary subscription.

[Approved decisions](../../../../docs/archive/001-first-slice/decisions-2026-12-13.md) · [Completion plan](../../../../docs/archive/001-first-slice/completion-plan.md). Requirements and recorded implementation status are separate; see the completion plan for remaining verification.

## Why it exists

Anyone can take part from one link with just a name, as with the sheet. The club link and the setup link must not be guessable or changeable. DataProtection signs them so the app can trust them.

## What it allows

- Organisers share the club's one link, which stays the same until they reset it.
- Attendees register, vote, host and nominate from the club link without an account.
- Anyone with the club link sees the published tables.
- New members join from the club link; the first organiser sets up the club from the setup link.

## How it works

1. The app makes a link and signs it with the deployment's key ring.
2. Each kind of link has its own purpose, so one kind cannot be used as another.
3. When someone opens a link, the app checks the signature and reads what it points to. The club link names its version, so a reset link stops working.

---

## Settings

| Setting | What it changes | Default |
| --- | --- | --- |
| None | It has no settings; it uses the deployment's ASP.NET Core Data Protection key ring | — |

## Journeys

### Organiser

- Copy or reset the club link → Members (`/organiser/members`).
- Set up the club → the setup link (`/setup/{token}`).

### Host

- None.

### Attendee

- Register and vote → the club link (`/n/{link}`). Works without an account.
- See the tables → the club link, on the night (`/n/{link}/nights/{nightId}`). Works without an account.
- Join the club → the club link; "Sign in instead" (`/join/{link}`) joins with an account.

## Technical

- **Extension point interface:** `IClubLinks` (Membership.Contracts), filled by `ClubLinkTokens`; `SetupLinkTokens` signs the setup link. Since the one club link (2026-12-09) there is no `IGameNightLinks`, `ITableLinks` or `IInviteLinks`. `IMessageLinks` (Notifications.Contracts), the links put into messages, is filled by the host (`GameKnights.Host/Links/MessageLinks.cs`).
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; the key ring is the deployment's.
- **Projects:** `GameKnights.GameNights.Links.DataProtection` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
