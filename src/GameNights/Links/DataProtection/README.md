# DataProtection (GameNights › Links)

## Why it exists

Anyone can take part from one link with just a name, as with the sheet. That link, the tables link, invites and the setup link must not be guessable or changeable. DataProtection signs them so the app can trust them.

## What it allows

- Organisers share one open link for a night, and replace or close it.
- Attendees register and vote from the open link without an account.
- Anyone with the tables link sees the published tables.
- New members join from an invite link; the first organiser sets up the club from the setup link.

## How it works

1. The app makes a link and signs it with the deployment's key ring.
2. Each kind of link has its own purpose, so one kind cannot be used as another.
3. When someone opens a link, the app checks the signature and reads what it points to.

---

## Settings

| Setting | What it changes | Default |
| --- | --- | --- |
| None | It has no settings; it uses the deployment's ASP.NET Core Data Protection key ring | — |

## Journeys

### Organiser

- Share, replace or close the open link → Members (`/organiser/members`).
- Set up the club → the setup link (`/setup/{token}`).

### Host

- None.

### Attendee

- Register and vote → the open link (`/n/{link}`). Works without an account.
- See the tables → the tables link (`/t/{token}`). Works without an account.
- Join the club → an invite link (`/join/{invite}`).

## Technical

- **Slot interface:** `IGameNightLinks` (GameNights.Contracts), `ITableLinks` (Seating.Contracts), `IInviteLinks` (Membership.Contracts) and `IMessageLinks` (Notifications.Contracts).
- **Phases:** none.
- **Messages:** none.
- **Data:** none of its own; the key ring is the deployment's.
- **Projects:** `GameKnights.GameNights.Links.DataProtection` (core). No `.Razor` or `.Mcp` project.
- **Status:** built.
