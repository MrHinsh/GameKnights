# selection

> **If you are editing a design, you MUST read [the design canvas rules](../../../docs/design-canvas/README.md#reconcile) first.** No design is ever edited without a full reconcile of every page the change touches: one uniform design, with no contradictions, no duplicates and no inconsistencies.

Code: `src/Selection/` ([README](../../../src/Selection/README.md)). Behaviour: [behaviour.md](behaviour.md).

## What it owns

- The selection mode, and the club's default one (`ClubSelectionDefaults`).
- Each night's phases, the host call and then voting, with their times and state, and its tables out by time
  (`phaseSchedule`). The club's phase schedule is GameNights'.
- Hosts and their nominations, each with its tutorial link.
- Ballots. Selection collects them and scores nothing: the games that run are decided at table building, in Seating.

There is one mode, Democracy: an open host call, host picks, ranked choice, then table building. A Democracy night has
a whole-night and a guided presentation ([behaviour](behaviour.md#sheet-view-and-the-night-page)).

## Screens

Selection's screens are areas shown on GameNights' pages.

| Area | Where | Who |
| --- | --- | --- |
| Phase banner | Night page and My picks | Everyone |
| Host games | In place on `/n/{link}/nights/{nightId}` | Members |
| My picks | `/n/{link}/nights/{nightId}/picks/{personId}` | Members |
| Sheet view (Democracy) | In place on `/n/{link}/nights/{nightId}` (`?view=whole-night`), from `GameKnights.Selection.Modes.Democracy.Razor` | Members |
| View line and the app feedback question | Top of Sheet view, the Night page and My picks | Everyone, unless the club turns the view switch off |

`/host-call` goes to the current night's Night page, and `/n/{link}/nights/{nightId}/host` to that of the night it names,
each with hosting open (`?host=1`).

## API and MCP tools

The checked list is `tests/Architecture/ParityTests.cs`.

| Moment | MCP tool |
| --- | --- |
| See the games offered; search, filter and sort them | `list_offered_games` ([filters](#filters-on-the-games-offered)) |
| See and set my picks: the places, the OK and Not for me marks, and the marks remembered from last time | `get_my_picks`, `set_my_picks` (my own picks only) |
| Say I will play any game, in place of picks | `set_my_picks` (`anyGame`, `preferredComplexity`) |
| Find a game on BGG, among the games the club already knows (`clubGamesOnly`), or among BGG's other games (`otherBggGamesOnly`), with how many members own or want it. Optional `sort`: `wanted`, `host`, `name`, `complexity` or `time` ([the orders](../library/behaviour.md#collection)); left out, the club's cached games come first, then BGG's others | `search_games` |
| See my nominations for a night (`GET /api/game-nights/{id}/host-call`), or for the current one when `gameNightId` is left out (`GET /api/host-call`) | `get_my_nominations` (optional `gameNightId`) |
| Nominate a game: on BGG, not on BGG, or a club game added before | `nominate_game` |
| Put a game at Game 1, 2 or 3, in place of the one there | `nominate_game` (`number`) |
| Change a game I added that is not on BGG | `edit_game` |
| Withdraw; mark preferred; set players | `withdraw_nomination`, `mark_preferred_nomination`, `set_nomination_players` |
| Add or remove an expansion | `add_expansion`, `remove_expansion` |
| Give a tutorial link | `set_tutorial_link` |
| Organiser: nominate or withdraw for a member | `nominate_for_member` (no screen) |
| Organiser: see every strategy by stage, and each selection mode's phases (`modePhases`) | `list_strategies` (no screen) |
| See the whole of a Democracy night at once | `get_democracy_night` |

Nominating as a name-only member works through the club link and has no tool, as name-only members have no account.
The phase operations are listed in [game-nights](../game-nights/README.md#api-and-mcp-tools).

### Refusals

These are particular to nominating. Those for phases, voting and any game are in [rules.md](../rules.md) and
[behaviour.md](behaviour.md).

| Code | When |
| --- | --- |
| `night-full`, `already-waiting`, `people-waiting` | Nominating, for someone who isn't coming and [has no place](../rules.md#the-attendee-limit) |
| `game-not-found` | Nominating, for oneself or for a member, an add-on or a game BGG doesn't know |
| `bgg-unavailable` | Nominating, for oneself or for a member, or adding or removing an expansion, when BGG has to be asked for the game and doesn't answer |
| `nomination-number-invalid` | Nominating with a number outside 1 to the club's most per host |
| `nomination-limit` | Nominating at the most games per host, unless the number given is one the host's games already hold |
| `nomination-not-found` | Withdrawing, marking preferred or changing a nomination that doesn't exist or, for an organiser acting for a member, isn't that member's |

### Filters on the games offered

- `list_offered_games` and `GET /api/me/nights/{id}` take optional `players`, `playTime` (`short`, `medium` or `long`)
  and `hidePicked`, which hides what I've picked.
- `list_offered_games` also takes `sort` (`wanted`, `host`, `name`, `complexity` or `time`), and `complexity` (Light,
  Medium, Heavy, Very heavy or Not rated), which the tool applies itself, and gives each game's. Sorted by `complexity`
  or `time`, a game with no weight or no playing time comes last.

### What the queries give

Two operations are for members with an account; anyone else is refused with `members-only`:

| Need | API | Used by |
| --- | --- | --- |
| A night's offered games, filtered and searched, with their hosts and ranked counts, how many games are offered before filtering, the night's date, whether voting is open, and the ranks and marks | `GET /api/me/nights/{id}/offered-games` (`GetOfferedGamesAsync`, an `OfferedGamesView`; the filters the night's own answer takes, and `search`) | `list_offered_games` |
| What can be picked: how many places (`maxRanks`), the `mode`, whether My picks fills places in order (`picksFillInOrder`), and the offered games' names | `GET /api/me/nights/{id}/offered-games/to-pick` (`GetOfferedGamesToPickAsync`, an `OfferedGamesToPickView`) | `get_my_picks`, `set_my_picks` |

Given only when asked:

| Answer | Parameter | Gives | Who asks |
| --- | --- | --- | --- |
| A Democracy night | `includeRefusals` | What the caller would be refused now (`refusals`) | `get_democracy_night` |
| A Democracy night | `includeNightPresentation` | How Democracy nights are presented to the caller. The club's setting for the view switch (`offerNightPresentationChoice`) is always given | `get_democracy_night` |
| A host's nominations, and every change that answers with them | `includePoints` | The points so far | The Night page's Host games; the tools |
| A ballot | `includeRemembered` | The marks remembered from earlier nights | My picks when it opens the ballot, `get_my_picks` |

- **A whole Democracy night** is read in one call (`GET /api/nights/{nightId}/democracy`, `get_democracy_night`). It
  refuses the same nights as the Night page: a past night, or one that isn't a Democracy night, is 404
  `night-not-found`. `nightOpened` is false for a night not open yet.
- **`refusals`** holds, for each change, the code it would be refused with (`sign-in-or-name-required` for someone
  neither signed in nor known by name), or null for a change the caller may make now. For a nomination, null does not
  cover the most games per host: at that limit a game is refused with `nomination-limit`, unless its number is in use,
  when it replaces that game.
- **A ballot's `places`** has one entry a place, each choice in the place it holds, and is what scoring, table
  building, stats and exports read. Its `ranks` are the same games in order, with the empty places left out. In a
  Democracy night's answer, `ranks` has one entry a place, null where it is empty.
- **`picksFillInOrder`** is in the night's own answer, and `get_my_picks` and `set_my_picks` both give it. When what
  can be picked can't be read, both tools are refused and `set_my_picks` saves nothing.
- **Separate queries.** The offered games (`GetOfferedGamesAsync`) and how many people ranked each
  (`GetRankedCountsAsync`) are separate. `GetHostsAsync` gives nights' hosts, `GetPeopleWhoHaveChosenAsync` who has
  picks or any game, and `GetBallotAsync` one person's ballot. The offered games, the ballots (`GetBallotsAsync`) and
  the phases (`GetPhasesAsync`) are read for one night or many. `CountNightsOfferedAsync` gives how many of a set of
  nights each game was offered at, counted in the database. Several hosts offering a game for one night count once.
- **Whether a ballot would be accepted.** `WouldAcceptBallotAsync` (`ISelectionQueries`) says so before its person is
  registered. It reads the night's phases and offered games once, and is asked only when a `ballot` is sent with a
  registration. `IRankOfferedGames.MayCastAsync` says so for someone who is registered.

## Extension points

| Point | Strategies | Folder |
| --- | --- | --- |
| Selection mode (declares the night's phases) | Democracy | `src/Selection/Modes/` |
| Host selection | Open host call (`Volunteer` in the code) | `src/Selection/HostSelection/` |
| Game offering | Host picks | `src/Selection/GameOffering/` |
| Participant choice | Ranked choice | `src/Selection/ParticipantChoice/` |

## Related

- Rules: [Phases, Hosting and nominations, Voting](../rules.md).
- Design history: [docs/archive/design.md](../../archive/design.md) (Selection modes, Democracy, Ranked choice).
