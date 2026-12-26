# HostPicks (Selection › GameOffering)

> **If you are editing a design, you MUST read [the design canvas rules](../../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Design: "Host games" is [Host games](../../../../docs/design-canvas/selection/game-offering/host-picks/HostGames.html), shown in place on [the Night page](../../../../docs/design-canvas/game-nights/core/NightPage.html) (FR-012c), with the later decisions in [the design canvas README](../../../../docs/design-canvas/README.md#later-decisions-that-override-the-boards).

## Why it exists

Hosts know which of their games they can bring and run. Players learn a game from its tutorial link; whether a host also teaches it is up to them. (Today a host can also say how it is learned; #137 removes that.) In the sheet, each host listed up to three. HostPicks keeps that limit, and lets hosts say how many can play and which expansions they will add.

On Sheet view (#113) the same finder opens alone (`FinderOnly`), for "Host games" and for each of Game 1 to 3 (`Number`), where another game replaces the one there.

## What it allows

- Hosts nominate up to a set number of games, found by name or BGG link.
- Hosts may mark one game as preferred, set the player range and add expansions.
- Hosts withdraw a game they can no longer bring.
- Participants see each game with its player range before they vote.

## How it works

1. A host presses "Host games" on the Night page while the host call is open; the other hosts' games and who picked them stay in view (FR-012c).
2. They search for a game by name or paste a BGG link, and nominate it.
3. Each game has a number, 1 to the most a host may bring, and keeps it (#113, FR-019): choosing a game for a number in use replaces the one there. No game is preferred until they mark one; withdrawing it leaves none preferred.
4. They set the player range, which starts at BGG's range (or an expansion's maximum) but is not limited by it, and add any expansions.
5. When voting opens, participants see the nominated games.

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

- Check enough games are offered → Organise (`/organiser`).
- Nominate for a host by assistant → `nominate_for_member`.

### Host

- Nominate a game, by name or BGG link → the Night page (`/n/{link}/nights/{nightId}`), with "Host games" (decided 2026-12-10; there is no separate page), signed in or with no account from the club's link. "Host games" is in the Night page's hero and opens the search and the host's nominations in place, above "Games offered"; a game not on BGG can be nominated too, from a "Not on BGG? Add it yourself" link in that search (FR-012d, T232): name, players and playing time, with weight, link and picture optional; it is kept in the club's games for anyone to nominate again (NM-28, decided 2026-12-10).
- Set players, add or remove expansions, mark a preferred game, withdraw a game → the same area.

### Attendee

- See the offered games → the Night page (`/n/{link}/nights/{nightId}`, any upcoming night). Works without an account.
- Nominate games (which is what makes a person a host in Democracy; there is no "offer to host" step, decided 2026-12-09) → the same area from the club's link, as a name-only member. Works without an account.

## Technical

- **Extension point interface:** `IGameOfferingPolicy` in `GameKnights.Selection.Contracts`. `Offer` checks the limit and the player range.
- **Phases:** none of its own; it runs inside the host call.
- **Messages:** none.
- **Data:** none of its own. Nominations are Selection's data.
- **Projects:** `GameKnights.Selection.GameOffering.HostPicks` (core) and `GameKnights.Selection.GameOffering.HostPicks.Razor` (`NominateGames`, the "Offer games" area). No `.Mcp` project.
- **Status:** built.
