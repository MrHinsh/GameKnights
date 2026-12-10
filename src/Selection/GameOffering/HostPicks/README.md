# HostPicks (Selection › GameOffering)

## Why it exists

Hosts know which of their games they can bring and run. Players learn a game from a video unless its host offers to teach it. In the sheet, each host listed up to three. HostPicks keeps that limit, and lets hosts say how many can play and which expansions they will add.

## What it allows

- Hosts nominate up to a set number of games, found by name or BGG link.
- Hosts may mark one game as preferred, set the player range and add expansions.
- Hosts withdraw a game they can no longer bring.
- Attendees see each game with its player range before they vote.

## How it works

1. A host opens Nominate games while the host call is open.
2. They search for a game by name or paste a BGG link, and nominate it. Nominating signs them up for the night, and the game counts as one of their picks (decided 2026-12-10; `SignUpNominatingHost` handles GamesOffered and signs up through GameNights' own use case).
3. No game is preferred until they mark one; withdrawing it leaves none preferred.
4. They set the player range, which starts at BGG's range (or an expansion's maximum) but is not limited by it, and add any expansions.
5. When voting opens, attendees see the nominated games.

---

## Settings

From `HostPicksSettings`:

| Setting | What it changes | Default |
| --- | --- | --- |
| `GamesPerHost` | How many games each host may nominate; taken from `ClubSettings.MaxNominationsPerHost` | 3 |
| `MaxExpansions` | How many expansions a nominated game may list | 10 |
| `MaxExpansionNameLength` | The longest expansion name allowed, in characters | 100 |

## Journeys

### Organiser

- Check enough games are offered → Dashboard (`/organiser`).
- Nominate for a host by assistant → MCP (not built).

### Host

- Nominate a game, by name or BGG link → "Offer games" area of Nominate games (`/host-call`), or with no account from the club's link (`/n/{link}/nights/{nightId}/host`).
- Set players, add or remove expansions, mark a preferred game, withdraw a game → the same area.

### Attendee

- See the offered games → the game night page on the club's link (`/n/{link}`, any upcoming night). Works without an account.
- Nominate games (which is what makes a person a host in Democracy; there is no "offer to host" step, decided 2026-12-09) → the same area from the club's link, as a name-only member. Works without an account.

## Technical

- **Extension point interface:** `IGameOfferingPolicy` in `GameKnights.Selection.Contracts`. `Offer` checks the limit and the player range.
- **Phases:** none of its own; it runs inside the host call.
- **Messages:** none.
- **Data:** none of its own. Nominations are Selection's data.
- **Projects:** `GameKnights.Selection.GameOffering.HostPicks` (core) and `GameKnights.Selection.GameOffering.HostPicks.Razor` (`NominateGames`, the "Offer games" area). No `.Mcp` project.
- **Status:** built.
