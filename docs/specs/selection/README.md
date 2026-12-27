# selection

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Selection/` ([README](../../../src/Selection/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns today

The selection mode, the phases of a night (the host call, then voting), hosts, nominations with their
tutorial link, and ballots. Today it also holds teaching choices and teach answers; #137 removes both. It collects ballots and scores nothing: the games
that run are decided at table building, in Seating. It owns the club's default selection mode
(`ClubSelectionDefaults`, #117); a night's settings snapshot keeps points only for nights opened before #117.

One mode is built, Democracy: an open host call, host picks, ranked choice, then table building. Other modes and
strategies are Feature issues #15 and #16. A Democracy night has a whole-night and a guided presentation (#113; see
[behaviour.md](behaviour.md)).

## Screens

Selection's screens are areas shown on GameNights' pages.

| Area | Where | Who |
| --- | --- | --- |
| Phase banner | Night page and My picks | Everyone |
| Host games (nominate) | In place on `/n/{link}/nights/{nightId}` | Anyone with the link, signed-in members |
| My picks (and teach answers, built today; #137 removes them) | `/n/{link}/nights/{nightId}/picks/{personId}` | Anyone with the link, signed-in members |
| Sheet view (Democracy, #113) | In place on `/n/{link}/nights/{nightId}` (`?view=whole-night`), from `GameKnights.Selection.Modes.Democracy.Razor` | Anyone with the link, signed-in members |
| View line and the switch-back question | Top of Sheet view, the Night page and My picks | Everyone, unless the club turns the view switch off |

`/host-call` and `/n/{link}/nights/{nightId}/host` are old addresses that go to the Night page with hosting open.

## API and MCP tools

The checked list is `tests/Architecture/ParityTests.cs`.

| Moment | MCP tool |
| --- | --- |
| See the games offered; search, filter and sort them, by players, playing time, teaching and hiding what I've picked among the filters | `list_offered_games` (optional `players`, `playTime` short, medium or long, `teaching` (built today; #137 removes it), `hidePicked`; the same filters on `GET /api/me/nights/{id}`; and on `list_offered_games` only, `complexity` Light, Medium, Heavy, Very heavy or, with #113, not built yet, Not rated) |
| See and set my picks: the places, the OK and Not for me marks, and the marks remembered from last time | `get_my_picks`, `set_my_picks` (my own picks only) |
| Say I will play any game, in place of picks | `set_my_picks` (`anyGame`) |
| Say which games I need taught or already know (built today; #137 removes it) | `set_teach_answers` |
| Find a game on BGG, or among the games the club already knows (`clubGamesOnly`; #149, not built yet), with how many members own or want it | `search_games` |
| See my nominations (and how many voters need a teach, built today; #137 removes the count) | `get_my_nominations` |
| Nominate a game (on BGG, not on BGG, or a club game added before); `night-full`, `already-waiting` or `people-waiting` for someone who isn't coming and has no place; `game-not-found` for an add-on (#149, not built yet) or a game BGG doesn't know; `bgg-unavailable` when BGG has to be asked for the game and doesn't answer | `nominate_game` |
| Put a game at Game 1, 2 or 3, in place of the one there (`nomination-number-invalid`) | `nominate_game` (`number`) |
| Change a game I added that is not on BGG | `edit_game` |
| Withdraw; mark preferred; set players | `withdraw_nomination`, `mark_preferred_nomination`, `set_nomination_players` |
| Add or remove an expansion; `bgg-unavailable` when BGG has to be asked for the game and doesn't answer | `add_expansion`, `remove_expansion` |
| Give a tutorial link | `set_tutorial_link` |
| Set how the game is learned (built today; #137 removes it) | `set_nomination_teaching` |
| Turn table teach on or off for my table (built today; #137 removes it) | `set_table_teach` |
| Organiser: nominate or withdraw for a member; `game-not-found` for an add-on (#149, not built yet) or a game BGG doesn't know; `bgg-unavailable` when BGG has to be asked for the game and doesn't answer | `nominate_for_member` (no screen) |
| Organiser: see every strategy by stage (with #115, not built yet: and each selection mode's phases, `modePhases`) | `list_strategies` (no screen) |
| See the whole of a Democracy night at once | `get_democracy_night` |

With #45, not built yet, two operations for the member's own nights, as the ballot is:

| Need | API | Used by |
| --- | --- | --- |
| A night's offered games, filtered and searched, with their hosts and ranked counts, how many games are offered before filtering, the night's date, whether voting is open, and the ranks and marks | `GET /api/me/nights/{id}/offered-games` (`GetOfferedGamesAsync`, an `OfferedGamesView`; the filters the night's own answer takes, and `search`; the tool applies `complexity` itself) | `list_offered_games` |
| What can be picked: how many places (`maxRanks`), the `mode`, whether My picks fills places in order (`picksFillInOrder`), and the offered games' names | `GET /api/me/nights/{id}/offered-games/to-pick` (`GetOfferedGamesToPickAsync`, an `OfferedGamesToPickView`) | `get_my_picks`, `set_my_picks`, which both give `picksFillInOrder` |

Given only when asked, with #45, not built yet:

| Answer | Parameter | Gives | Who asks |
| --- | --- | --- | --- |
| A Democracy night | `includeRefusals` | What the caller would be refused now | `get_democracy_night` |
| A Democracy night | `includeNightPresentation` | How Democracy nights are presented to the caller | `get_democracy_night` |
| A host's nominations, and every change that answers with them | `includePoints` | The points so far, how many need a teach, and the teach default | The Night page's Host games; the tools |
| A ballot | `includeRemembered` | The marks remembered from earlier nights | My picks when it opens the ballot, `get_my_picks` |

Nominating as a name-only member works through the club link and has no tool, as name-only members have no
account. The phase operations (close now, extend, open and reopen, all from Night control) are listed in
[game-nights](../game-nights/README.md). With #137, not built yet: close now from Organise, and change a night's times from Night control.

## Extension points

| Point | Built | Folder |
| --- | --- | --- |
| Selection mode (declares the night's phases) | Democracy | `src/Selection/Modes/` |
| Host selection | Open host call (code name `Volunteer`) | `src/Selection/HostSelection/` |
| Game offering | Host picks | `src/Selection/GameOffering/` |
| Participant choice | Ranked choice | `src/Selection/ParticipantChoice/` |

## Related

- Rules: [Phases, Hosting and nominations, Voting](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Selection modes, Democracy, Ranked choice).
