# GameNights

## Why it exists

The club meets on set nights, and people need to say they are coming. GameNights keeps each night and who is coming; the club link anyone can use with just a name opens every night.

## What it owns

Game nights and series, registrations, the reserve list, guests and check-in. The club link is Membership's.

Built so far: a game night and its registrations. Series, the reserve list, guests and check-in are not built, and a night can be made only by the seed data. Decided 2026-12-09 and not built: a registration's answer of Going, Maybe or Can't make it, with counts against capacity (spec FR-048, task T182).

Projects: `GameKnights.GameNights` (Domain/, Application/, Data/ and Api/), `GameKnights.GameNights.Contracts` (requests, responses, events, queries and extension point interfaces), and `GameKnights.GameNights.Razor` (screens).

## Extension points

- [Links](Links/README.md): how signed links are made and read.

## Shared screens

- The club link (`/n/{link}`, one link for the club, the same until an organiser resets it): the full attendee system with no account. It lists every upcoming night (all series and one-offs); the person types or picks their name once, then registers for, withdraws from, votes on (the "Players choose" area) and nominates for any night, and sees its tables once published (`/n/{link}/nights/{nightId}`, or `?night=`).
- The attendee cookie: the link is the key. Opening the link sets a first-party cookie (`club_link`: HttpOnly, SameSite=Lax, protected with Data Protection, one year, renewed on each visit) holding the link and, once given, the name-only member id. A later visit to the home page goes straight back in; resetting the link ends that, because the cookie holds the link token itself. "Not you? Forget me on this device" clears it. A browser with neither the cookie nor a link, not signed in, sees only the message to get the link from an organiser.

## AI assistant tools (MCP)

`GameKnights.GameNights.Mcp` is this capability's MCP front end, served by the MCP server at `/mcp` to people with an account. Its tools call the API through `GameKnights.Api.Client`, like the screens; the full list is in [contracts/mcp-tools.md](../../specs/001-first-slice/contracts/mcp-tools.md).

- `list_upcoming_nights`, `get_night`, `register_for_night`, `withdraw_from_night` (`NightTools`), and the read-only resource `club://nights/upcoming`.
- Organisers: `get_organiser_dashboard` (`OrganiserNightTools`).
- Organisers, the night on paper (`ExportTools`): `export_registrations_csv`, everyone registered for a night with their picks, as CSV text (FR-030).
