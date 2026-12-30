# selection

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Selection/` ([README](../../../src/Selection/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

The selection mode, the phases of a night (the host call, then voting), hosts, nominations with their
tutorial link, and ballots. It collects ballots and scores nothing: the games
that run are decided at table building, in Seating. It owns the club's default selection mode
(`ClubSelectionDefaults`).

There is one mode, Democracy: an open host call, host picks, ranked choice, then table building. A Democracy night has a
whole-night and a guided presentation (see [behaviour.md](behaviour.md)).

## Screens

Selection's screens are areas shown on GameNights' pages.

| Area | Where | Who |
| --- | --- | --- |
| Phase banner | Night page and My picks | Everyone |
| Host games (nominate) | In place on `/n/{link}/nights/{nightId}` | Club members, and anyone not signed in who has the link |
| My picks | `/n/{link}/nights/{nightId}/picks/{personId}` | Club members, and anyone not signed in who has the link |
| Sheet view (Democracy) | In place on `/n/{link}/nights/{nightId}` (`?view=whole-night`), from `GameKnights.Selection.Modes.Democracy.Razor` | Club members, and anyone not signed in who has the link |
| View line and the switch-back question | Top of Sheet view, the Night page and My picks | Everyone, unless the club turns the view switch off |

`/host-call` and `/n/{link}/nights/{nightId}/host` are old addresses that go to the Night page with hosting open.

## API and MCP tools

The checked list is `tests/Architecture/ParityTests.cs`.

| Moment | MCP tool |
| --- | --- |
| See the games offered; search, filter and sort them, by players, playing time and hiding what I've picked among the filters | `list_offered_games` (optional `players`, `playTime` short, medium or long, `hidePicked`; the same filters on `GET /api/me/nights/{id}`; and on `list_offered_games` only, `complexity` Light, Medium, Heavy, Very heavy or Not rated) |
| See and set my picks: the places, the OK and Not for me marks, and the marks remembered from last time | `get_my_picks`, `set_my_picks` (my own picks only) |
| Say I will play any game, in place of picks | `set_my_picks` (`anyGame`, `preferredComplexity`) |
| Find a game on BGG, among the games the club already knows (`clubGamesOnly`), or among BGG's other games (`otherBggGamesOnly`), with how many members own or want it | `search_games` |
| See my nominations | `get_my_nominations` |
| Nominate a game (on BGG, not on BGG, or a club game added before); `night-full`, `already-waiting` or `people-waiting` for someone who isn't coming and has no place; `game-not-found` for an add-on or a game BGG doesn't know; `bgg-unavailable` when BGG has to be asked for the game and doesn't answer | `nominate_game` |
| Put a game at Game 1, 2 or 3, in place of the one there (`nomination-number-invalid`) | `nominate_game` (`number`) |
| Change a game I added that is not on BGG | `edit_game` |
| Withdraw; mark preferred; set players | `withdraw_nomination`, `mark_preferred_nomination`, `set_nomination_players` |
| Add or remove an expansion; `bgg-unavailable` when BGG has to be asked for the game and doesn't answer | `add_expansion`, `remove_expansion` |
| Give a tutorial link | `set_tutorial_link` |
| Organiser: nominate or withdraw for a member; `nomination-not-found` when the nomination isn't that member's; `game-not-found` for an add-on or a game BGG doesn't know; `bgg-unavailable` when BGG has to be asked for the game and doesn't answer | `nominate_for_member` (no screen) |
| Organiser: see every strategy by stage, and each selection mode's phases (`modePhases`) | `list_strategies` (no screen) |
| See the whole of a Democracy night at once | `get_democracy_night` |

Two operations, like the ballot's, are for members of the club; anyone else is refused with `members-only`:

| Need | API | Used by |
| --- | --- | --- |
| A night's offered games, filtered and searched, with their hosts and ranked counts, how many games are offered before filtering, the night's date, whether voting is open, and the ranks and marks | `GET /api/me/nights/{id}/offered-games` (`GetOfferedGamesAsync`, an `OfferedGamesView`; the filters the night's own answer takes, and `search`; the tool applies `complexity` itself) | `list_offered_games` |
| What can be picked: how many places (`maxRanks`), the `mode`, whether My picks fills places in order (`picksFillInOrder`), and the offered games' names | `GET /api/me/nights/{id}/offered-games/to-pick` (`GetOfferedGamesToPickAsync`, an `OfferedGamesToPickView`) | `get_my_picks`, `set_my_picks`, which both give `picksFillInOrder` |

Given only when asked:

| Answer | Parameter | Gives | Who asks |
| --- | --- | --- | --- |
| A Democracy night | `includeRefusals` | What the caller would be refused now | `get_democracy_night` |
| A Democracy night | `includeNightPresentation` | How Democracy nights are presented to the caller. The club's setting for the view switch (`offerNightPresentationChoice`) is always given | `get_democracy_night` |
| A host's nominations, and every change that answers with them | `includePoints` | The points so far | The Night page's Host games; the tools |
| A ballot | `includeRemembered` | The marks remembered from earlier nights | My picks when it opens the ballot, `get_my_picks` |

Nominating as a name-only member works through the club link and has no tool, as name-only members have no
account. The phase operations (close now, from Organise; change a night's times and reopen, from Night control; open, with
no screen) are listed in [game-nights](../game-nights/README.md).

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Selection mode (declares the night's phases) | Democracy | `src/Selection/Modes/` |
| Host selection | Open host call (code name `Volunteer`) | `src/Selection/HostSelection/` |
| Game offering | Host picks | `src/Selection/GameOffering/` |
| Participant choice | Ranked choice | `src/Selection/ParticipantChoice/` |

## Related

- Rules: [Phases, Hosting and nominations, Voting](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Selection modes, Democracy, Ranked choice).
